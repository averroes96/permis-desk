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

## Update, 27 December 2026: held at QuestPDF 2026.6.0

The program used QuestPDF 2026.9.2 until this date. Its 32-bit native library imports `GetSystemTimePreciseAsFileTime`, a function that appeared in Windows 8. Windows 7 refuses to load a library with a missing import, so on a 32-bit Windows 7 the program starts and every PDF fails. Every version from 2026.6.1 on has this import, in the 32-bit library only. 2026.6.0 is the last one without it. In that version, everything the library imports exists in Windows 7 SP1, in 32-bit and in 64-bit.

QuestPDF comes with a second native library, `qpdf.dll`. The 64-bit one also needs Microsoft's Universal C Runtime, which a Windows 7 that stayed offline may not have, and which the setup does not bring (corrected on 28 December 2026: this record said that it did). The program never loads that library: QuestPDF uses it only for `DocumentOperation`, which merges or changes finished PDF files. `Windows7LibraryTests` fails if the program starts to use it.

The program therefore uses 2026.6.0, on every Windows, so that a document is the same on all of them. Correcting the import in the library ourselves was ruled out: the Community License allows changes for internal use only.

What the older version changes, measured on 514 generated documents of every layout, up to 600 rows:

- The page counts are the same and so are the pages. Text moves by less than one point.
- Arabic text copied out of a PDF loses its dotted letters, and Arabic words cannot be searched for. Both already failed for any word with a dotted letter. French text still copies and searches, apart from a stray space here and there.
- QuestPDF 2026.9.2 fixed a table with row spans that could go on for ever. The exam list has such a table: lists of 1 to 40 candidates, with short and long names, all finish.

Before moving to another version:

1. `Windows7LibraryTests` must pass. It reads the import tables of the packaged libraries and refuses any function that is not on its list of functions present in Windows 7.
2. Read the release notes from 2026.6.1 on: several settings and font methods were renamed in 2026.9.0, and a character missing from the fonts stops the document by default.
3. Generate the documents with both versions and compare them.

This rests on the contents of the files. A PDF made on a 32-bit Windows 7 is still owed, and the rule above stands: release notes do not mention Windows 7 PDF support before it exists.
