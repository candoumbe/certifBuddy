//! Native side of the overlay windows: companion placement, wandering, drag, click-through, bubble
//! placement (`CompanionWindow`, `ReviewInvitationWindow.PlaceNextTo`, `ReviewPromptWindow.ApplySize`),
//! companion context menu and notification-area icon (`CompanionTrayIcon`).
//!
//! Geometry is computed in physical pixels of the monitor hosting the companion; v1 sizes (DIPs) are
//! multiplied by that monitor's scale factor.

use std::sync::Mutex;
use std::time::{Duration, Instant};

use serde::Serialize;
use tauri::image::Image;
use tauri::menu::{Menu, MenuItem, PredefinedMenuItem};
use tauri::tray::{MouseButton, MouseButtonState, TrayIcon, TrayIconBuilder, TrayIconEvent};
use tauri::{AppHandle, Emitter, Manager, Monitor, PhysicalPosition, PhysicalSize};

use super::controller::{Controller, Snapshot};
use super::runtime::{AppState, COMPANION, INVITATION, PROMPT, show_main_window, with_controller};
use crate::core::layout::{
    BubbleSide, NormalizedPosition, Point, PointerGesture, Random, Rect, Size, Wanderer, can_wander, clamp_to_work_area,
    denormalize, normalize, place_bubble,
};
use crate::core::text::text;

const COMPANION_BASE_SIZE: f64 = 128.0;
const DEFAULT_POSITION: NormalizedPosition = NormalizedPosition { x: 0.95, y: 0.9 };
const INVITATION_WIDTH: f64 = 452.0;
const INVITATION_GAP: f64 = 12.0;
const PROMPT_BASE_WIDTH: f64 = 500.0;
const PROMPT_MAX_HEIGHT: f64 = 620.0;
const PROMPT_GAP: f64 = 2.0;
/// `SystemParameters.MinimumHorizontalDragDistance` / `MinimumVerticalDragDistance` defaults.
const DRAG_THRESHOLD: f64 = 4.0;
const MOTION_INTERVAL: Duration = Duration::from_millis(40);

#[derive(Debug, Clone)]
struct MonitorArea {
    name: Option<String>,
    work_area: Rect,
    scale: f64,
}

impl MonitorArea {
    fn from(monitor: &Monitor) -> Self {
        let area = monitor.work_area();
        Self {
            name: monitor.name().cloned(),
            work_area: Rect {
                left: f64::from(area.position.x),
                top: f64::from(area.position.y),
                width: f64::from(area.size.width),
                height: f64::from(area.size.height),
            },
            scale: monitor.scale_factor(),
        }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct BubbleLayout {
    pub side: BubbleSide,
    /// Vertical offset of the tail from the bubble center, in CSS pixels before `zoom`.
    pub tail_offset: f64,
    pub zoom: f64,
}

#[derive(Debug, Clone, Copy, PartialEq, Serialize)]
#[serde(rename_all = "camelCase")]
struct Motion {
    moving: bool,
    moving_left: bool,
}

pub struct TrayItems {
    _icon: TrayIcon,
    countdown: MenuItem<tauri::Wry>,
    visibility: MenuItem<tauri::Wry>,
    assistant: MenuItem<tauri::Wry>,
    show_application: MenuItem<tauri::Wry>,
    settings: MenuItem<tauri::Wry>,
    wandering: MenuItem<tauri::Wry>,
    exit: MenuItem<tauri::Wry>,
    last: Option<MenuState>,
}

pub struct Overlay {
    monitor: Option<MonitorArea>,
    position: Point,
    size_percent: i32,
    bubble_percent: i32,
    wanderer: Wanderer,
    last_motion: Option<Instant>,
    motion: Motion,
    gesture: PointerGesture,
    drag_origin: Option<(Point, Point)>,
    invitation_height: f64,
    prompt_height: f64,
    invitation_layout: Option<BubbleLayout>,
    prompt_layout: Option<BubbleLayout>,
    mask: Option<[u32; 32]>,
    ignoring_cursor: Option<bool>,
    restored: bool,
    icon_preset: Option<String>,
    tray: Option<TrayItems>,
}

impl Default for Overlay {
    fn default() -> Self {
        Self {
            monitor: None,
            position: Point { x: 0.0, y: 0.0 },
            size_percent: 100,
            bubble_percent: 100,
            wanderer: Wanderer::new(Random::from_time()),
            last_motion: None,
            motion: Motion { moving: false, moving_left: false },
            gesture: PointerGesture::default(),
            drag_origin: None,
            invitation_height: 0.0,
            prompt_height: 0.0,
            invitation_layout: None,
            prompt_layout: None,
            mask: None,
            ignoring_cursor: None,
            restored: false,
            icon_preset: None,
            tray: None,
        }
    }
}

fn overlay_state(app: &AppHandle) -> std::sync::MutexGuard<'_, Overlay> {
    let state: tauri::State<'_, OverlayState> = app.state();
    let _trace = super::trace::Section::enter("overlay_state: waiting for overlay lock");
    state.inner().0.lock().unwrap_or_else(|poisoned| poisoned.into_inner())
}

pub struct OverlayState(pub Mutex<Overlay>);

impl Overlay {
    fn scale(&self) -> f64 {
        self.monitor.as_ref().map_or(1.0, |monitor| monitor.scale)
    }

    fn work_area(&self) -> Rect {
        self.monitor.as_ref().map_or(Rect { left: 0.0, top: 0.0, width: 1920.0, height: 1080.0 }, |monitor| monitor.work_area)
    }

    fn companion_size(&self) -> Size {
        let side = COMPANION_BASE_SIZE * f64::from(self.size_percent) / 100.0 * self.scale();
        Size { width: side, height: side }
    }

    fn companion_bounds(&self) -> Rect {
        let size = self.companion_size();
        Rect { left: self.position.x, top: self.position.y, width: size.width, height: size.height }
    }

    fn monitor_at(app: &AppHandle, point: Point) -> Option<MonitorArea> {
        app.monitor_from_point(point.x, point.y).ok().flatten().map(|monitor| MonitorArea::from(&monitor))
    }

    fn refresh_monitor(&mut self, app: &AppHandle) {
        let _trace = super::trace::Section::enter("overlay::refresh_monitor");
        let bounds = self.companion_bounds();
        if let Some(monitor) = Self::monitor_at(app, Point { x: bounds.left + bounds.width / 2.0, y: bounds.top + bounds.height / 2.0 }) {
            self.monitor = Some(monitor);
        }
    }

    /// `RestorePosition`: saved monitor, else primary, else the monitor at the origin.
    fn restore(&mut self, app: &AppHandle, controller: &Controller) {
        let _trace = super::trace::Section::enter("overlay::restore");
        let settings = &controller.settings;
        self.size_percent = settings.avatar_size_percent;
        self.bubble_percent = settings.bubble_size_percent;
        let monitors = app.available_monitors().unwrap_or_default();
        let monitor = monitors
            .iter()
            .find(|monitor| monitor.name().is_some() && monitor.name() == settings.monitor_device_id.as_ref())
            .cloned()
            .or_else(|| app.primary_monitor().ok().flatten())
            .or_else(|| app.monitor_from_point(0.0, 0.0).ok().flatten());
        if let Some(monitor) = monitor {
            self.monitor = Some(MonitorArea::from(&monitor));
        }
        let saved = match (settings.position_x, settings.position_y) {
            (Some(x), Some(y)) if x.is_finite() && y.is_finite() => NormalizedPosition { x, y },
            _ => DEFAULT_POSITION,
        };
        self.position = denormalize(self.work_area(), self.companion_size(), saved).unwrap_or(self.work_area().top_left());
        self.restored = true;
        self.apply_companion(app);
    }

    fn apply_companion(&self, app: &AppHandle) {
        let _trace = super::trace::Section::enter("overlay::apply_companion");
        if let Some(window) = app.get_webview_window(COMPANION) {
            let size = self.companion_size();
            let _ = window.set_size(PhysicalSize::new(size.width.round() as u32, size.height.round() as u32));
            let _ = window.set_position(PhysicalPosition::new(self.position.x.round() as i32, self.position.y.round() as i32));
        }
    }

    fn move_to(&mut self, app: &AppHandle, point: Point) {
        let _trace = super::trace::Section::enter("overlay::move_to");
        self.position = point;
        if let Some(window) = app.get_webview_window(COMPANION) {
            let _ = window.set_position(PhysicalPosition::new(point.x.round() as i32, point.y.round() as i32));
        }
    }

    /// `ReviewInvitationWindow.UpdatePlacement` and `ReviewPromptWindow.ApplySize/UpdatePlacement`.
    fn place_bubbles(&mut self, app: &AppHandle) {
        let _trace = super::trace::Section::enter("overlay::place_bubbles");
        let scale = self.scale();
        let work_area = self.work_area();
        let companion = self.companion_bounds();
        let center = companion.top + companion.height / 2.0;

        let invitation_height = if self.invitation_height > 0.0 { self.invitation_height } else { 100.0 } * scale;
        let size = Size { width: INVITATION_WIDTH * scale, height: invitation_height };
        let placement = place_bubble(work_area, companion, size, INVITATION_GAP * scale);
        let layout = BubbleLayout {
            side: placement.side,
            tail_offset: (center - placement.bounds.top - size.height / 2.0) / scale,
            zoom: 1.0,
        };
        Self::apply_bubble(app, INVITATION, placement.bounds);
        if self.invitation_layout != Some(layout) {
            self.invitation_layout = Some(layout);
            let _ = app.emit_to(INVITATION, "bubble-layout", layout);
        }

        let zoom = (f64::from(self.bubble_percent) / 100.0)
            .min(work_area.width / scale / PROMPT_BASE_WIDTH)
            .min(work_area.height / scale / PROMPT_MAX_HEIGHT);
        let max_height = PROMPT_MAX_HEIGHT * zoom * scale;
        let height = if self.prompt_height > 0.0 { (self.prompt_height * scale).min(max_height) } else { max_height.min(240.0 * scale) };
        let size = Size { width: PROMPT_BASE_WIDTH * zoom * scale, height };
        let placement = place_bubble(work_area, companion, size, PROMPT_GAP * scale);
        let layout = BubbleLayout {
            side: placement.side,
            tail_offset: (center - placement.bounds.top - height / 2.0) / scale / zoom,
            zoom,
        };
        Self::apply_bubble(app, PROMPT, placement.bounds);
        if self.prompt_layout != Some(layout) {
            self.prompt_layout = Some(layout);
            let _ = app.emit_to(PROMPT, "bubble-layout", layout);
        }
    }

    fn apply_bubble(app: &AppHandle, label: &str, bounds: Rect) {
        if let Some(window) = app.get_webview_window(label) {
            let size = PhysicalSize::new(bounds.width.round().max(1.0) as u32, bounds.height.round().max(1.0) as u32);
            if window.inner_size().ok() != Some(size) {
                let _ = window.set_size(size);
            }
            let position = PhysicalPosition::new(bounds.left.round() as i32, bounds.top.round() as i32);
            if window.outer_position().ok() != Some(position) {
                let _ = window.set_position(position);
            }
        }
    }

    fn set_motion(&mut self, app: &AppHandle, motion: Motion) {
        let _trace = super::trace::Section::enter("overlay::set_motion");
        if self.motion != motion {
            self.motion = motion;
            let _ = app.emit_to(COMPANION, "companion-motion", motion);
        }
    }

    /// Lets clicks pass through transparent sprite pixels, like a layered WPF window.
    fn update_click_through(&mut self, app: &AppHandle, visible: bool) {
        let _trace = super::trace::Section::enter("overlay::update_click_through");
        let ignore = if !visible || self.gesture.is_active() {
            false
        } else {
            match (self.mask, app.cursor_position()) {
                (Some(mask), Ok(cursor)) => {
                    let bounds = self.companion_bounds();
                    let point = Point { x: cursor.x, y: cursor.y };
                    if bounds.contains(point) {
                        let column = (((point.x - bounds.left) / bounds.width) * 32.0).floor().clamp(0.0, 31.0) as usize;
                        let row = (((point.y - bounds.top) / bounds.height) * 32.0).floor().clamp(0.0, 31.0) as usize;
                        mask[row] & (1 << column) == 0
                    } else {
                        true
                    }
                }
                _ => false,
            }
        };
        if self.ignoring_cursor != Some(ignore) {
            if let Some(window) = app.get_webview_window(COMPANION) {
                if window.set_ignore_cursor_events(ignore).is_ok() {
                    self.ignoring_cursor = Some(ignore);
                }
            }
        }
    }
}

/// Synchronizes sizes and bubble placement with the latest controller state (called from `publish`).
pub fn sync(app: &AppHandle, controller: &Controller, snapshot: &Snapshot) {
    let Some(state) = app.try_state::<OverlayState>() else {
        return;
    };
    let mut overlay = state.0.lock().unwrap_or_else(|poisoned| poisoned.into_inner());
    if !overlay.restored {
        overlay.restore(app, controller);
    }
    let size_changed = overlay.size_percent != controller.settings.avatar_size_percent;
    let bubble_changed = overlay.bubble_percent != controller.settings.bubble_size_percent;
    if size_changed {
        // `SetSizePercent`: resize, forget the walk target and stay inside the work area.
        overlay.size_percent = controller.settings.avatar_size_percent;
        overlay.wanderer.reset();
        let clamped = clamp_to_work_area(overlay.work_area(), overlay.companion_size(), overlay.position).unwrap_or(overlay.position);
        overlay.position = clamped;
        overlay.apply_companion(app);
    }
    if bubble_changed {
        overlay.bubble_percent = controller.settings.bubble_size_percent;
    }
    overlay.place_bubbles(app);
    let menu = MenuState::of(controller, snapshot);
    if let Some(tray) = overlay.tray.as_mut() {
        tray.update(menu);
    }
    let preset_changed = overlay.icon_preset.as_deref() != Some(controller.settings.avatar_preset_id.as_str());
    if preset_changed {
        overlay.icon_preset = Some(controller.settings.avatar_preset_id.clone());
        refresh_icons(app, &controller.settings.avatar_preset_id);
    }
}

fn motion_tick(app: &AppHandle) {
    let _trace = super::trace::Section::enter("overlay::motion_tick");
    let flags = {
        let state = app.state::<AppState>();
        let controller = state.controller.lock().unwrap_or_else(|poisoned| poisoned.into_inner());
        controller.motion_flags()
    };
    let mut overlay = overlay_state(app);
    if !overlay.restored {
        return;
    }
    let dragged = overlay.gesture.is_active();
    let wandering = flags.visible && can_wander(flags.assistant_active, flags.question_displayed, dragged, flags.wandering_enabled);
    if !wandering {
        if overlay.last_motion.take().is_some() {
            overlay.wanderer.reset();
            let moving_left = overlay.motion.moving_left;
            overlay.set_motion(app, Motion { moving: false, moving_left });
        }
    } else {
        let now = Instant::now();
        let elapsed = overlay.last_motion.map_or(Duration::ZERO, |last| now - last);
        overlay.last_motion = Some(now);
        let current = overlay.position;
        // v1 walks in DIPs (24 DIP/s): convert to DIPs and back.
        let scale = overlay.scale();
        let to_dip = |point: Point| Point { x: point.x / scale, y: point.y / scale };
        let work_area = overlay.work_area();
        let work_area_dip = Rect {
            left: work_area.left / scale,
            top: work_area.top / scale,
            width: work_area.width / scale,
            height: work_area.height / scale,
        };
        let size = overlay.companion_size();
        let size_dip = Size { width: size.width / scale, height: size.height / scale };
        let next_dip = overlay.wanderer.advance(to_dip(current), work_area_dip, size_dip, elapsed);
        let next = Point { x: next_dip.x * scale, y: next_dip.y * scale };
        let next = if (next.x - current.x).abs() < 1e-6 && (next.y - current.y).abs() < 1e-6 { current } else { next };
        let moving_left = if next.x < current.x {
            true
        } else if next.x > current.x {
            false
        } else {
            overlay.motion.moving_left
        };
        overlay.set_motion(app, Motion { moving: next != current, moving_left });
        if next != current {
            overlay.move_to(app, next);
            overlay.place_bubbles(app);
        }
    }
    overlay.update_click_through(app, flags.visible);
}

/// Starts the 40 ms motion timer (`_motionTimer`) and the click-through tracking.
pub fn start(app: AppHandle) {
    std::thread::spawn(move || loop {
        std::thread::sleep(MOTION_INTERVAL);
        motion_tick(&app);
    });
}

// ---------- Commands ----------

#[tauri::command(async)]
pub fn companion_pointer_down(app: AppHandle) {
    let mut overlay = overlay_state(&app);
    let Ok(cursor) = app.cursor_position() else {
        return;
    };
    let cursor = Point { x: cursor.x, y: cursor.y };
    overlay.gesture.begin(cursor);
    overlay.drag_origin = Some((cursor, overlay.position));
}

#[tauri::command(async)]
pub fn companion_pointer_move(app: AppHandle) {
    let mut overlay = overlay_state(&app);
    let (Some((cursor_start, window_start)), Ok(cursor)) = (overlay.drag_origin, app.cursor_position()) else {
        return;
    };
    let cursor = Point { x: cursor.x, y: cursor.y };
    let threshold = DRAG_THRESHOLD * overlay.scale();
    if !overlay.gesture.is_dragging() && !overlay.gesture.try_start_drag(cursor, threshold, threshold) {
        return;
    }
    let desired = Point { x: window_start.x + cursor.x - cursor_start.x, y: window_start.y + cursor.y - cursor_start.y };
    // `ConstrainMoveHook`: keep the window inside the work area of the monitor under the cursor.
    let area = Overlay::monitor_at(&app, cursor).map_or(overlay.work_area(), |monitor| monitor.work_area);
    let size = overlay.companion_size();
    let next = clamp_to_work_area(area, size, desired).unwrap_or(desired);
    overlay.move_to(&app, next);
    overlay.place_bubbles(&app);
}

#[tauri::command(async)]
pub fn companion_pointer_up(app: AppHandle) {
    let (was_click, commit) = {
        let mut overlay = overlay_state(&app);
        let dragged = overlay.gesture.is_dragging();
        let was_click = overlay.gesture.complete();
        overlay.drag_origin = None;
        let mut commit = None;
        if dragged {
            // `CommitPosition`.
            overlay.wanderer.reset();
            overlay.refresh_monitor(&app);
            let size = overlay.companion_size();
            let work_area = overlay.work_area();
            let clamped = clamp_to_work_area(work_area, size, overlay.position).unwrap_or(overlay.position);
            overlay.move_to(&app, clamped);
            overlay.place_bubbles(&app);
            if let (Some(name), Some(position)) = (
                overlay.monitor.as_ref().and_then(|monitor| monitor.name.clone()).filter(|name| !name.is_empty()),
                normalize(work_area, size, clamped),
            ) {
                commit = Some((name, position));
            }
        }
        (was_click, commit)
    };
    if let Some((device, position)) = commit {
        with_controller(&app, |controller| controller.save_companion_position(&device, position.x, position.y));
    }
    if was_click {
        with_controller(&app, Controller::companion_click);
    }
}

/// Current sprite frame opacity, one 32-bit row mask per pixel row.
#[tauri::command(async)]
pub fn companion_hit_mask(app: AppHandle, rows: Vec<u32>) {
    let mut overlay = overlay_state(&app);
    overlay.mask = <[u32; 32]>::try_from(rows.as_slice()).ok();
}

/// `CompanionHidden`: the disappear animation ended.
#[tauri::command(async)]
pub fn companion_hidden(app: AppHandle) {
    let visible = {
        let state = app.state::<AppState>();
        let controller = state.controller.lock().unwrap_or_else(|poisoned| poisoned.into_inner());
        controller.should_show_companion()
    };
    if !visible {
        if let Some(window) = app.get_webview_window(COMPANION) {
            let _ = window.hide();
        }
    }
}

/// Rendered bubble height in CSS pixels (after zoom), for `SizeToContent="Height"`.
#[tauri::command(async)]
pub fn bubble_height(app: AppHandle, window: tauri::Window, height: f64) {
    if !height.is_finite() || height <= 0.0 {
        return;
    }
    let mut overlay = overlay_state(&app);
    match window.label() {
        INVITATION => overlay.invitation_height = height,
        PROMPT => overlay.prompt_height = height,
        _ => return,
    }
    overlay.place_bubbles(&app);
}

#[tauri::command(async)]
pub fn bubble_layout(app: AppHandle, window: tauri::Window) -> Option<BubbleLayout> {
    let overlay = overlay_state(&app);
    match window.label() {
        INVITATION => overlay.invitation_layout,
        PROMPT => overlay.prompt_layout,
        _ => None,
    }
}

// ---------- Menus ----------

/// `CompanionMenuState`.
#[derive(Debug, Clone, PartialEq)]
pub struct MenuState {
    countdown: Option<String>,
    visibility: String,
    can_toggle_visibility: bool,
    assistant: String,
    show_application: String,
    settings: String,
    wandering: String,
    exit: String,
}

impl MenuState {
    fn of(controller: &Controller, snapshot: &Snapshot) -> Self {
        let language = controller.settings.ui_language.as_str();
        Self {
            countdown: snapshot.companion.next_question_countdown.clone(),
            visibility: snapshot.home.companion_visibility_label.clone(),
            can_toggle_visibility: snapshot.home.companion_visibility_enabled,
            assistant: text(if snapshot.companion.is_assistant_active { "PauseAssistant" } else { "ResumeAssistant" }, language),
            show_application: text("ShowApplication", language),
            settings: text("CompanionSettingsShortcut", language),
            wandering: text(
                if controller.settings.companion_wandering_enabled { "DisableCompanionWandering" } else { "EnableCompanionWandering" },
                language,
            ),
            exit: text("ExitApplication", language),
        }
    }
}

const MENU_SHOW_APPLICATION: &str = "menu-show-application";
const MENU_VISIBILITY: &str = "menu-companion-visibility";
const MENU_ASSISTANT: &str = "menu-assistant";
const MENU_SETTINGS: &str = "menu-companion-settings";
const MENU_WANDERING: &str = "menu-wandering";
const MENU_EXIT: &str = "menu-exit";
const MENU_COUNTDOWN: &str = "menu-countdown";

impl TrayItems {
    fn update(&mut self, state: MenuState) {
        let _trace = super::trace::Section::enter("overlay::tray_update");
        if self.last.as_ref() == Some(&state) {
            return;
        }
        let _ = self.countdown.set_text(state.countdown.clone().unwrap_or_default());
        let _ = self.countdown.set_enabled(false);
        let _ = self.visibility.set_text(&state.visibility);
        let _ = self.visibility.set_enabled(state.can_toggle_visibility);
        let _ = self.assistant.set_text(&state.assistant);
        let _ = self.show_application.set_text(&state.show_application);
        let _ = self.settings.set_text(&state.settings);
        let _ = self.wandering.set_text(&state.wandering);
        let _ = self.exit.set_text(&state.exit);
        self.last = Some(state);
    }
}

fn build_menu(app: &AppHandle, state: &MenuState, include_countdown: bool) -> tauri::Result<(Menu<tauri::Wry>, [MenuItem<tauri::Wry>; 7])> {
    let show_application = MenuItem::with_id(app, MENU_SHOW_APPLICATION, &state.show_application, true, None::<&str>)?;
    let countdown = MenuItem::with_id(app, MENU_COUNTDOWN, state.countdown.clone().unwrap_or_default(), false, None::<&str>)?;
    let visibility = MenuItem::with_id(app, MENU_VISIBILITY, &state.visibility, state.can_toggle_visibility, None::<&str>)?;
    let assistant = MenuItem::with_id(app, MENU_ASSISTANT, &state.assistant, true, None::<&str>)?;
    let settings = MenuItem::with_id(app, MENU_SETTINGS, &state.settings, true, None::<&str>)?;
    let wandering = MenuItem::with_id(app, MENU_WANDERING, &state.wandering, true, None::<&str>)?;
    let exit = MenuItem::with_id(app, MENU_EXIT, &state.exit, true, None::<&str>)?;
    let menu = Menu::new(app)?;
    menu.append(&show_application)?;
    menu.append(&PredefinedMenuItem::separator(app)?)?;
    if include_countdown {
        menu.append(&countdown)?;
    }
    menu.append(&visibility)?;
    menu.append(&assistant)?;
    menu.append(&settings)?;
    menu.append(&wandering)?;
    menu.append(&PredefinedMenuItem::separator(app)?)?;
    menu.append(&exit)?;
    Ok((menu, [countdown, visibility, assistant, show_application, settings, wandering, exit]))
}

/// Opens the companion context menu (`CompanionContextMenu`) at the cursor.
#[tauri::command(async)]
pub fn companion_context_menu(app: AppHandle) -> Result<(), String> {
    let state = {
        let app_state = app.state::<AppState>();
        let mut controller = app_state.controller.lock().unwrap_or_else(|poisoned| poisoned.into_inner());
        let snapshot = controller.snapshot();
        MenuState::of(&controller, &snapshot)
    };
    let include_countdown = state.countdown.is_some();
    let (menu, _) = build_menu(&app, &state, include_countdown).map_err(|error| error.to_string())?;
    let window = app.get_webview_window(COMPANION).ok_or("companion window missing")?;
    window.popup_menu(&menu).map_err(|error| error.to_string())
}

fn handle_menu(app: &AppHandle, id: &str) {
    match id {
        MENU_SHOW_APPLICATION => show_main_window(app),
        MENU_VISIBILITY => with_controller(app, Controller::toggle_companion_visibility),
        MENU_ASSISTANT => with_controller(app, Controller::toggle_assistant),
        MENU_SETTINGS => {
            show_main_window(app);
            let _ = app.emit_to(super::runtime::MAIN, "navigate", "companion");
        }
        MENU_WANDERING => with_controller(app, Controller::toggle_wandering),
        MENU_EXIT => super::runtime::exit_application(app),
        _ => {}
    }
}

/// Avatar idle frame used as tray and window icon (`AvatarWindowIcon`).
pub fn avatar_icon(preset_id: &str) -> Option<Image<'static>> {
    let bytes: &[u8] = match preset_id {
        "preset-owl" => include_bytes!("../../../public/avatars/preset-owl/idle/00.png"),
        "preset-fox" => include_bytes!("../../../public/avatars/preset-fox/idle/00.png"),
        "preset-axolotl" => include_bytes!("../../../public/avatars/preset-axolotl/idle/00.png"),
        "preset-sun" => include_bytes!("../../../public/avatars/preset-sun/idle/00.png"),
        "preset-cat" => include_bytes!("../../../public/avatars/preset-cat/idle/00.png"),
        "preset-dog" => include_bytes!("../../../public/avatars/preset-dog/idle/00.png"),
        "preset-panda" => include_bytes!("../../../public/avatars/preset-panda/idle/00.png"),
        "preset-gibbon" => include_bytes!("../../../public/avatars/preset-gibbon/idle/00.png"),
        "preset-chameleon" => include_bytes!("../../../public/avatars/preset-chameleon/idle/00.png"),
        _ => return None,
    };
    let decoded = image::load_from_memory_with_format(bytes, image::ImageFormat::Png).ok()?;
    // Nearest-neighbour upscaling keeps the pixel art crisp.
    let scaled = decoded.resize_exact(64, 64, image::imageops::FilterType::Nearest).to_rgba8();
    let (width, height) = scaled.dimensions();
    Some(Image::new_owned(scaled.into_raw(), width, height))
}

/// Creates the notification-area icon (`InitializeTrayIcon`).
pub fn create_tray(app: &AppHandle) -> tauri::Result<()> {
    let (state, preset, language) = {
        let app_state = app.state::<AppState>();
        let mut controller = app_state.controller.lock().unwrap_or_else(|poisoned| poisoned.into_inner());
        let snapshot = controller.snapshot();
        (MenuState::of(&controller, &snapshot), controller.settings.avatar_preset_id.clone(), controller.settings.ui_language.clone())
    };
    let (menu, [countdown, visibility, assistant, show_application, settings, wandering, exit]) = build_menu(app, &state, true)?;
    let mut builder = TrayIconBuilder::with_id("certifbuddy")
        .tooltip(text("ApplicationTitle", &language))
        .menu(&menu)
        .show_menu_on_left_click(false)
        .on_tray_icon_event(|tray, event| {
            if let TrayIconEvent::Click { button: MouseButton::Left, button_state: MouseButtonState::Up, .. } = event {
                show_main_window(tray.app_handle());
            }
        });
    if let Some(icon) = avatar_icon(&preset).or_else(|| app.default_window_icon().cloned()) {
        builder = builder.icon(icon);
    }
    let icon = builder.build(app)?;
    overlay_state(app).tray = Some(TrayItems {
        _icon: icon,
        countdown,
        visibility,
        assistant,
        show_application,
        settings,
        wandering,
        exit,
        last: Some(state),
    });
    // Menu events arrive on the main thread, which must never wait for the controller lock: a
    // thread holding it may itself be waiting for the main thread (window getters).
    app.on_menu_event(|app, event| {
        let app = app.clone();
        let id = event.id().as_ref().to_owned();
        std::thread::spawn(move || handle_menu(&app, &id));
    });
    Ok(())
}

/// Updates the tray and window icons after an avatar change.
pub fn refresh_icons(app: &AppHandle, preset_id: &str) {
    let _trace = super::trace::Section::enter("overlay::refresh_icons");
    if let Some(icon) = avatar_icon(preset_id) {
        if let Some(tray) = app.tray_by_id("certifbuddy") {
            let _ = tray.set_icon(Some(icon.clone()));
        }
        if let Some(window) = app.get_webview_window(super::runtime::MAIN) {
            let _ = window.set_icon(icon);
        }
    }
}

/// `BubblePreview_Click` / `CloseBubblePreview`.
#[tauri::command(async)]
pub fn set_bubble_preview(app: AppHandle, open: bool) {
    with_controller(&app, |controller| {
        controller.bubble_preview = open && controller.prompt_card_id().is_none();
    });
}

/// Prompt card edited from the bubble became stale (`EditCard_Click` → `CloseAfterCardDeletion`).
#[tauri::command(async)]
pub fn prompt_close_stale(app: AppHandle, card_id: String) {
    with_controller(&app, |controller| controller.close_prompt_after_card_deletion(&card_id));
}
