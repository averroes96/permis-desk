# ADR 004 — French, Arabic, and right-to-left layout

- Status: Accepted
- Date: 2026-11-30

## Context

French and Arabic both ship in the first release. The operator chooses the language during setup and can change it later. Stored facts about candidates must survive a language change. Arabic needs a mirrored layout and correct document rendering. A French Windows 7 installation may have no Arabic font.

## Decision

Interface sentences live in French and Arabic resource sets with identical keys. A test fails when a key exists in only one set. Business code does not contain French or Arabic literals.

The desktop shell sets `FlowDirection` from the active language and sets `xml:lang` so digits and mixed text follow that language. Configurable labels that a school can rename (document types, payment methods, categories) store `label_fr` and `label_ar`.

The application embeds an OFL-licensed Arabic font and a Latin font.

Dates display as `DD/MM/YYYY` and times as 24-hour clock values. Stored lesson times are school-local civil times for Africa/Algiers.

Document templates are localized separately from the shell. An Arabic template sets right-to-left flow. A template always states that it is an internal school document.

## Consequences

- Adding a screen includes both resource sets in the same change.
- Search covers Latin names, Arabic names, phone numbers, and public codes.
- Font files and their licence travel in the installer.
- Inno Setup shows French and Arabic together on installer pages, because its wizard is not a full right-to-left shell. The WPF first-run wizard is where the language is actually selected.
