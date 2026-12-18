//! Port of `CompanionLayout`, `CompanionWanderer`, `CompanionPointerGesture` and `CompanionMotionPolicy`.

use std::time::Duration;

#[derive(Debug, Clone, Copy, PartialEq)]
pub struct Point {
    pub x: f64,
    pub y: f64,
}

#[derive(Debug, Clone, Copy, PartialEq)]
pub struct Size {
    pub width: f64,
    pub height: f64,
}

#[derive(Debug, Clone, Copy, PartialEq)]
pub struct Rect {
    pub left: f64,
    pub top: f64,
    pub width: f64,
    pub height: f64,
}

impl Rect {
    pub fn right(&self) -> f64 {
        self.left + self.width
    }

    pub fn bottom(&self) -> f64 {
        self.top + self.height
    }

    pub fn top_left(&self) -> Point {
        Point { x: self.left, y: self.top }
    }

    pub fn contains(&self, point: Point) -> bool {
        point.x >= self.left && point.x < self.right() && point.y >= self.top && point.y < self.bottom()
    }
}

#[derive(Debug, Clone, Copy, PartialEq)]
pub struct NormalizedPosition {
    pub x: f64,
    pub y: f64,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, serde::Serialize)]
#[serde(rename_all = "camelCase")]
pub enum BubbleSide {
    Right,
    Left,
}

#[derive(Debug, Clone, Copy, PartialEq)]
pub struct BubblePlacement {
    pub side: BubbleSide,
    pub bounds: Rect,
}

fn clamp(value: f64, minimum: f64, maximum: f64) -> f64 {
    value.max(minimum).min(maximum)
}

/// Keeps a window inside the work area; aligns it on the top-left when it is larger.
pub fn clamp_to_work_area(work_area: Rect, size: Size, top_left: Point) -> Option<Point> {
    if !top_left.x.is_finite() || !top_left.y.is_finite() {
        return None;
    }
    Some(Point {
        x: clamp(top_left.x, work_area.left, work_area.left.max(work_area.right() - size.width)),
        y: clamp(top_left.y, work_area.top, work_area.top.max(work_area.bottom() - size.height)),
    })
}

fn normalize_axis(offset: f64, free_space: f64) -> f64 {
    if free_space <= 0.0 { 0.0 } else { clamp(offset / free_space, 0.0, 1.0) }
}

pub fn normalize(work_area: Rect, size: Size, top_left: Point) -> Option<NormalizedPosition> {
    let clamped = clamp_to_work_area(work_area, size, top_left)?;
    Some(NormalizedPosition {
        x: normalize_axis(clamped.x - work_area.left, work_area.width - size.width),
        y: normalize_axis(clamped.y - work_area.top, work_area.height - size.height),
    })
}

pub fn denormalize(work_area: Rect, size: Size, position: NormalizedPosition) -> Option<Point> {
    if !position.x.is_finite() || !position.y.is_finite() {
        return None;
    }
    Some(Point {
        x: work_area.left + clamp(position.x, 0.0, 1.0) * (work_area.width - size.width).max(0.0),
        y: work_area.top + clamp(position.y, 0.0, 1.0) * (work_area.height - size.height).max(0.0),
    })
}

/// Places a bubble beside the companion, vertically centered and kept inside the work area.
pub fn place_bubble(work_area: Rect, companion: Rect, bubble: Size, gap: f64) -> BubblePlacement {
    let space_right = work_area.right() - companion.right() - gap;
    let space_left = companion.left - work_area.left - gap;
    let side = if bubble.width <= space_right {
        BubbleSide::Right
    } else if bubble.width <= space_left {
        BubbleSide::Left
    } else if space_right >= space_left {
        BubbleSide::Right
    } else {
        BubbleSide::Left
    };
    let desired = Point {
        x: match side {
            BubbleSide::Right => companion.right() + gap,
            BubbleSide::Left => companion.left - gap - bubble.width,
        },
        y: companion.top + (companion.height - bubble.height) / 2.0,
    };
    let top_left = clamp_to_work_area(work_area, bubble, desired).unwrap_or(work_area.top_left());
    BubblePlacement {
        side,
        bounds: Rect { left: top_left.x, top: top_left.y, width: bubble.width, height: bubble.height },
    }
}

/// Small deterministic generator (xorshift64*) standing in for `System.Random`.
#[derive(Debug, Clone)]
pub struct Random(u64);

impl Random {
    pub fn new(seed: u64) -> Self {
        Self(seed.max(1))
    }

    pub fn from_time() -> Self {
        let nanos = std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .map(|duration| duration.as_nanos() as u64)
            .unwrap_or(0x9E37_79B9_7F4A_7C15);
        Self::new(nanos ^ 0x9E37_79B9_7F4A_7C15)
    }

    /// Uniform value in [0, 1).
    pub fn next_f64(&mut self) -> f64 {
        let mut x = self.0;
        x ^= x >> 12;
        x ^= x << 25;
        x ^= x >> 27;
        self.0 = x;
        (x.wrapping_mul(0x2545_F491_4F6C_DD1D) >> 11) as f64 / (1u64 << 53) as f64
    }
}

const MAXIMUM_STEP: Duration = Duration::from_secs(1);

/// Slow random walk with rests between targets.
#[derive(Debug, Clone)]
pub struct Wanderer {
    random: Random,
    speed_per_second: f64,
    minimum_rest: Duration,
    maximum_rest: Duration,
    remaining_rest: Duration,
    target: Option<Point>,
}

impl Wanderer {
    pub fn new(random: Random) -> Self {
        Self::with_settings(random, 24.0, Duration::from_secs(2), Duration::from_secs(8))
    }

    pub fn with_settings(random: Random, speed_per_second: f64, minimum_rest: Duration, maximum_rest: Duration) -> Self {
        assert!(speed_per_second.is_finite() && speed_per_second > 0.0, "speed must be positive");
        assert!(maximum_rest >= minimum_rest, "maximum rest must be >= minimum rest");
        Self { random, speed_per_second, minimum_rest, maximum_rest, remaining_rest: Duration::ZERO, target: None }
    }

    pub fn target(&self) -> Option<Point> {
        self.target
    }

    pub fn advance(&mut self, current: Point, work_area: Rect, size: Size, elapsed: Duration) -> Point {
        let position = clamp_to_work_area(work_area, size, current).unwrap_or(work_area.top_left());
        if elapsed.is_zero() {
            return position;
        }
        let elapsed = elapsed.min(MAXIMUM_STEP);
        if !self.remaining_rest.is_zero() {
            self.remaining_rest = self.remaining_rest.saturating_sub(elapsed);
            return position;
        }
        let target = match self.target {
            Some(target) if clamp_to_work_area(work_area, size, target) == Some(target) => target,
            _ => {
                let target = self.pick_target(work_area, size);
                self.target = Some(target);
                target
            }
        };
        let delta_x = target.x - position.x;
        let delta_y = target.y - position.y;
        let distance = (delta_x * delta_x + delta_y * delta_y).sqrt();
        let step = self.speed_per_second * elapsed.as_secs_f64();
        if distance <= step {
            self.target = None;
            let range = (self.maximum_rest - self.minimum_rest).as_secs_f64();
            self.remaining_rest = self.minimum_rest + Duration::from_secs_f64(range * self.random.next_f64());
            return target;
        }
        Point { x: position.x + delta_x / distance * step, y: position.y + delta_y / distance * step }
    }

    pub fn reset(&mut self) {
        self.target = None;
        self.remaining_rest = Duration::ZERO;
    }

    fn pick_target(&mut self, work_area: Rect, size: Size) -> Point {
        let position = NormalizedPosition { x: self.random.next_f64(), y: self.random.next_f64() };
        denormalize(work_area, size, position).unwrap_or(work_area.top_left())
    }
}

/// Distinguishes a click from the start of a drag.
#[derive(Debug, Default, Clone)]
pub struct PointerGesture {
    origin: Option<Point>,
    dragging: bool,
}

impl PointerGesture {
    pub fn begin(&mut self, position: Point) {
        self.origin = Some(position);
        self.dragging = false;
    }

    pub fn is_active(&self) -> bool {
        self.origin.is_some()
    }

    pub fn is_dragging(&self) -> bool {
        self.dragging
    }

    pub fn try_start_drag(&mut self, position: Point, horizontal: f64, vertical: f64) -> bool {
        let Some(origin) = self.origin else {
            return false;
        };
        if self.dragging || ((position.x - origin.x).abs() < horizontal && (position.y - origin.y).abs() < vertical) {
            return false;
        }
        self.dragging = true;
        true
    }

    /// Ends the gesture; returns true when it was a click.
    pub fn complete(&mut self) -> bool {
        if self.origin.take().is_none() {
            return false;
        }
        let was_click = !self.dragging;
        self.dragging = false;
        was_click
    }
}

pub fn can_wander(assistant_active: bool, question_displayed: bool, dragged: bool, wandering_enabled: bool) -> bool {
    assistant_active && wandering_enabled && !question_displayed && !dragged
}

#[cfg(test)]
mod tests {
    use super::*;

    const WORK_AREA: Rect = Rect { left: 0.0, top: 0.0, width: 1000.0, height: 800.0 };
    const COMPANION: Size = Size { width: 100.0, height: 100.0 };

    fn point(x: f64, y: f64) -> Point {
        Point { x, y }
    }

    fn distance(from: Point, to: Point) -> f64 {
        ((to.x - from.x).powi(2) + (to.y - from.y).powi(2)).sqrt()
    }

    #[test]
    fn clamp_keeps_companion_inside_work_area() {
        for (x, y, ex, ey) in [(-50.0, -20.0, 0.0, 0.0), (950.0, 760.0, 900.0, 700.0), (400.0, 300.0, 400.0, 300.0)] {
            assert_eq!(clamp_to_work_area(WORK_AREA, COMPANION, point(x, y)), Some(point(ex, ey)));
        }
        let secondary = Rect { left: -1280.0, top: 0.0, width: 1280.0, height: 984.0 };
        assert_eq!(clamp_to_work_area(secondary, COMPANION, point(10.0, 990.0)), Some(point(-100.0, 884.0)));
        let tiny = Rect { left: 10.0, top: 20.0, width: 50.0, height: 50.0 };
        assert_eq!(clamp_to_work_area(tiny, COMPANION, point(300.0, 300.0)), Some(point(10.0, 20.0)));
    }

    #[test]
    fn normalize_round_trips_clamps_and_rejects_non_finite() {
        let normalized = normalize(WORK_AREA, COMPANION, point(450.0, 350.0)).unwrap();
        assert!((normalized.x - 0.5).abs() < 1e-9 && (normalized.y - 0.5).abs() < 1e-9);
        assert_eq!(denormalize(WORK_AREA, COMPANION, normalized), Some(point(450.0, 350.0)));
        assert_eq!(normalize(WORK_AREA, COMPANION, point(5000.0, -5000.0)), Some(NormalizedPosition { x: 1.0, y: 0.0 }));
        let exact = Rect { left: 0.0, top: 0.0, width: 100.0, height: 100.0 };
        assert_eq!(normalize(exact, COMPANION, point(0.0, 0.0)), Some(NormalizedPosition { x: 0.0, y: 0.0 }));
        let larger = Rect { left: 1000.0, top: 0.0, width: 2100.0, height: 1300.0 };
        assert_eq!(denormalize(larger, COMPANION, NormalizedPosition { x: 1.0, y: 0.5 }), Some(point(3000.0, 600.0)));
        assert_eq!(normalize(WORK_AREA, COMPANION, point(f64::NAN, 0.0)), None);
        assert_eq!(denormalize(WORK_AREA, COMPANION, NormalizedPosition { x: 0.0, y: f64::INFINITY }), None);
    }

    #[test]
    fn place_bubble_matches_v1_sides_and_bounds() {
        let bubble = Size { width: 300.0, height: 200.0 };
        let right = place_bubble(WORK_AREA, Rect { left: 100.0, top: 300.0, width: 100.0, height: 100.0 }, bubble, 8.0);
        assert_eq!(right.side, BubbleSide::Right);
        assert_eq!(right.bounds, Rect { left: 208.0, top: 250.0, width: 300.0, height: 200.0 });
        let left = place_bubble(WORK_AREA, Rect { left: 880.0, top: 300.0, width: 100.0, height: 100.0 }, bubble, 8.0);
        assert_eq!(left.side, BubbleSide::Left);
        assert_eq!(left.bounds, Rect { left: 572.0, top: 250.0, width: 300.0, height: 200.0 });
        let tall = Size { width: 300.0, height: 400.0 };
        assert_eq!(place_bubble(WORK_AREA, Rect { left: 100.0, top: 0.0, width: 100.0, height: 100.0 }, tall, 8.0).bounds.top, 0.0);
        assert_eq!(place_bubble(WORK_AREA, Rect { left: 100.0, top: 700.0, width: 100.0, height: 100.0 }, tall, 8.0).bounds.bottom(), 800.0);
        let narrow = Rect { left: 0.0, top: 0.0, width: 500.0, height: 800.0 };
        let neither = place_bubble(narrow, Rect { left: 150.0, top: 300.0, width: 100.0, height: 100.0 }, Size { width: 400.0, height: 200.0 }, 8.0);
        assert_eq!(neither.side, BubbleSide::Right);
        assert_eq!((neither.bounds.left, neither.bounds.right()), (100.0, 500.0));
    }

    #[test]
    fn wanderer_moves_slowly_stays_inside_and_rests() {
        let start = point(450.0, 350.0);
        let mut slow = Wanderer::with_settings(Random::new(7), 20.0, Duration::from_secs(2), Duration::from_secs(8));
        let next = slow.advance(start, WORK_AREA, COMPANION, Duration::from_secs(1));
        assert!(distance(start, next) > 0.0 && distance(start, next) <= 20.0 + 1e-9);
        let capped = slow.clone().advance(start, WORK_AREA, COMPANION, Duration::from_secs(600));
        assert!(distance(start, capped) <= 20.0 + 1e-9);
        assert_eq!(slow.advance(start, WORK_AREA, COMPANION, Duration::ZERO), start);

        let mut fast = Wanderer::with_settings(Random::new(42), 200.0, Duration::ZERO, Duration::from_secs(1));
        let mut position = start;
        let mut visited = std::collections::HashSet::new();
        for _ in 0..2000 {
            position = fast.advance(position, WORK_AREA, COMPANION, Duration::from_millis(100));
            assert!((0.0..=900.0).contains(&position.x) && (0.0..=700.0).contains(&position.y));
            visited.insert((position.x.to_bits(), position.y.to_bits()));
        }
        assert!(visited.len() > 100);

        let mut resting = Wanderer::with_settings(Random::new(3), 100_000.0, Duration::from_secs(5), Duration::from_secs(5));
        let reached = resting.advance(start, WORK_AREA, COMPANION, Duration::from_secs(1));
        assert_ne!(reached, start);
        assert_eq!(resting.advance(reached, WORK_AREA, COMPANION, Duration::from_secs(1)), reached);
        resting.reset();
        assert!(resting.target().is_none());
        assert!(distance(reached, resting.advance(reached, WORK_AREA, COMPANION, Duration::from_millis(40))) > 0.0);
    }

    #[test]
    fn wanderer_brings_back_position_when_work_area_shrinks() {
        let mut wanderer = Wanderer::new(Random::new(5));
        let smaller = Rect { left: 0.0, top: 0.0, width: 500.0, height: 400.0 };
        let next = wanderer.advance(point(850.0, 650.0), smaller, COMPANION, Duration::from_millis(40));
        assert!(next.x <= 400.0 && next.y <= 300.0);
    }

    #[test]
    fn pointer_gesture_distinguishes_click_and_drag() {
        let mut gesture = PointerGesture::default();
        assert!(!gesture.complete());
        gesture.begin(point(10.0, 10.0));
        assert!(!gesture.try_start_drag(point(13.0, 13.0), 4.0, 4.0));
        assert!(gesture.complete());
        gesture.begin(point(10.0, 10.0));
        assert!(gesture.try_start_drag(point(14.0, 10.0), 4.0, 4.0));
        assert!(!gesture.try_start_drag(point(30.0, 10.0), 4.0, 4.0));
        assert!(!gesture.complete());
    }

    #[test]
    fn motion_policy_matches_v1() {
        for (active, question, dragged, enabled, expected) in [
            (true, false, false, true, true),
            (false, false, false, true, false),
            (true, true, false, true, false),
            (true, false, true, true, false),
            (true, false, false, false, false),
        ] {
            assert_eq!(can_wander(active, question, dragged, enabled), expected);
        }
    }
}
