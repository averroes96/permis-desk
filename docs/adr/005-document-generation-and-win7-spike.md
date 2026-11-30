# ADR 005 — Document generation and the Windows 7 spike

- Status: Accepted
- Date: 2026-11-30

## Context

The first release prints and exports A4 documents in French and Arabic, offline, including Arabic names. PDF viewers do not reliably shape Arabic unless the producer places shaped glyphs.

QuestPDF 2026.9.2 targets .NET Standard 2.0, shapes Arabic, supports right-to-left layout, and runs without a network call or a licence server. Its commercial use is free under 1,000,000 USD annual publisher revenue, and paid above that. It embeds a current native Skia. Similar Skia builds have failed on Windows 7 because they depend on DirectX 12. QuestPDF's own documentation does not claim a Windows 7 test.

WPF on Windows 7 can print Arabic through the operating system text stack. That path does not produce a PDF by itself. Windows 7 has no built-in "Microsoft Print to PDF".

## Decision

Application code depends on `IDocumentRenderer` and on a WPF print-preview path. QuestPDF is the first PDF adapter, frozen to a specific version only after milestone M0 renders an Arabic A4 PDF on Windows 7 SP1 x86 and on Windows 7 SP1 x64.

If that spike fails, the adapter is replaced. Templates' inputs, the receipt totals, and the screens stay.

Print preview uses WPF regardless of the PDF spike.

## Consequences

- M0 is a scheduled milestone with a written result, not a hopeful dependency.
- Release notes do not mention Windows 7 PDF support before that result exists.
- A later change of PDF library, including a move to a paid QuestPDF tier or away from it, is confined to `AutoEcole.Documents`.
- An Arabic PDF produced on macOS or in Linux Docker does not satisfy the spike.
