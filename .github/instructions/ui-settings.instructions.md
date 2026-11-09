---
description: "Use when adding or moving desktop UI settings, preferences, commands, navigation, or related localization and tests. Covers where settings belong and when to add a section."
applyTo: "{CertifBuddy.Desktop/**/*.xaml,CertifBuddy.Desktop/MainWindow*.cs,CertifBuddy.Desktop/*Settings*.cs,CertifBuddy.Desktop/CompanionWindow*.cs,CertifBuddy.Core/UiText.cs,CertifBuddy.Core/PersistenceModels.cs,CertifBuddy.Tests/*WindowTests*.cs,CertifBuddy.Tests/UiTextTests.cs}"
---

# Desktop UI settings and navigation

Apply these rules when adding or relocating a user-facing setting, command, status, or settings section. First inspect the existing UI and behavior; this instruction guides new work and does not mean the proposed information architecture has already been implemented.

## Decide what the control represents

Classify each item by user intent before choosing its location or control:

- **Information** describes current or upcoming state. Show it where it helps the user decide what to do next; do not persist it as a preference.
- **Command** performs an action now, such as starting or pausing the assistant, showing or hiding the companion, or asking a question. Use a button or menu command. Do not model it as a persistent preference unless the user is explicitly choosing a default behavior.
- **Preference** changes behavior beyond the current action and is saved. Put it in Settings under the user-facing area it affects.
- **Form** contains related values that should be validated or applied together. Keep its fields and validation together, make save/cancel behavior clear, and preserve entered values when validation fails.

Do not confuse an action with a preference just because both can be expressed as on/off. A binary preference that takes effect immediately can use a toggle. A choice that needs confirmation or is part of a form should not look immediately applied. A button represents an action, not the saved state of a preference.

## Place items by user intent

- **Home** is for understanding the current state and performing frequent, immediate actions. A concise summary or shortcut to a setting is appropriate; duplicating its full configuration form is not.
- **Settings** is for durable preferences, grouped by the task or subject users expect to find them under, not by implementation class, storage location, or the screen where they happened to exist before.
- Prefer the existing settings areas when they match the user's mental model. The intended grouping in `Feedback-2026-11-06.md` is a useful starting point:
  - **Reviews**: cadence, invitation deferral, and interruptions that affect review timing.
  - **Companion**: appearance and display behavior, including visibility defaults, walking, size, and placement.
  - **Application**: interface language and theme, startup behavior, and application update information/actions.
- Keep operational state and facts separate from configurable behavior. For example, “the companion position is remembered” is explanatory information; choosing where it appears is a preference.
- Do not duplicate a setting across pages. Use a shortcut that navigates to its single configuration location.

## Add a settings section only when justified

Create a new section when it represents a distinct user goal or domain, related settings form a coherent group, and users are likely to look for them under a shared concept. A new code subsystem, one isolated option, or the need for a convenient shortcut is not by itself a reason to add a navigation section. Put an isolated setting in the closest existing section and explain it with a clear label or contextual help.

When placement is uncertain, prefer a small number of understandable sections and validate discoverability with a tree-search or card-sorting exercise rather than guessing. Do not add deeper navigation for simple groupings when headings within the selected settings view are sufficient.

## UX and implementation checks

- Use familiar, consistent language and make the setting's scope and effect clear.
- Make current state and the result of an action visible. Explain why an action is unavailable when that is not self-evident.
- Prefer recognition over recall: show relevant choices and state in context.
- Provide a clear way to cancel or recover from mistakes, especially for multi-field forms and changes with significant effects.
- Follow platform control conventions: use an immediate toggle for an immediately applied binary preference, a command control for an action, and explicit validation/apply behavior for grouped form changes.
- Preserve existing behavior unless the request explicitly changes it. Check related translations, accessibility names and keyboard navigation, persistence, error handling, and UI tests.
- Keep all user-visible text localized using the existing `UiText` patterns.

These are decision principles, not a mandate to reproduce the proposed layout verbatim. Nielsen Norman Group's usability heuristics are broad principles, not a prescribed settings taxonomy. Microsoft recommends toggles for binary settings that take effect immediately and check boxes when changes require extra steps:

- [Nielsen Norman Group: 10 Usability Heuristics](https://www.nngroup.com/articles/ten-usability-heuristics/)
- [Microsoft Learn: Guidelines for toggle switch controls](https://learn.microsoft.com/windows/apps/develop/ui/controls/toggles)
