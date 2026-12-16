using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using AutoEcole.Application;

namespace AutoEcole.Desktop
{
    public sealed class PrintPreviewWindow : Window
    {
        public PrintPreviewWindow(PrintableDocument document, Func<string, string> text)
        {
            Title = text(document.TitleKey);
            Width = 820;
            Height = 900;
            Background = (Brush)FindResource("Brush.Canvas");
            FlowDirection = document.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            var root = new DockPanel { Margin = new Thickness(24) };
            var print = new Button
            {
                Content = text("doc.print"),
                Style = (Style)FindResource("PrimaryButton"),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 12, 0, 0)
            };
            DockPanel.SetDock(print, Dock.Bottom);
            print.Click += (_, _) => Print(document, text);
            root.Children.Add(print);
            var viewer = new FlowDocumentScrollViewer { Document = Build(document, text) };
            root.Children.Add(viewer);
            Content = root;
        }

        private static void Print(PrintableDocument document, Func<string, string> text)
        {
            var dialog = new PrintDialog();
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            var flow = Build(document, text);
            flow.PageWidth = dialog.PrintableAreaWidth;
            flow.PageHeight = dialog.PrintableAreaHeight;
            flow.ColumnWidth = dialog.PrintableAreaWidth;
            dialog.PrintDocument(((IDocumentPaginatorSource)flow).DocumentPaginator, text(document.TitleKey));
        }

        private static FlowDocument Build(PrintableDocument document, Func<string, string> text)
        {
            var flow = new FlowDocument
            {
                FontFamily = new FontFamily("Noto Naskh Arabic"),
                FontSize = 14,
                PagePadding = new Thickness(48),
                FlowDirection = document.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
            };
            flow.Blocks.Add(Block(document.School.Name, 22));
            flow.Blocks.Add(Block(document.School.AddressLine + "  " + document.School.Commune + "  " + document.School.Wilaya, 14));
            flow.Blocks.Add(Block(text("doc.phone") + "  " + document.School.Phone, 14));
            flow.Blocks.Add(Block(text(document.TitleKey), 20));
            if (!string.IsNullOrEmpty(document.Number))
            {
                flow.Blocks.Add(Block(text("doc.number") + "  " + document.Number, 14));
            }

            foreach (var field in document.Fields)
            {
                flow.Blocks.Add(Block(text(field.CaptionKey) + "  " + field.Value, 14));
            }

            if (document.AmountMinor.HasValue)
            {
                flow.Blocks.Add(Block(text("doc.amount") + "  " + LedgerRules.FormatDinars(document.AmountMinor.Value) + " DA", 14));
            }

            if (document.BalanceMinor.HasValue)
            {
                flow.Blocks.Add(Block(text("doc.balance") + "  " + LedgerRules.FormatDinars(document.BalanceMinor.Value) + " DA", 14));
            }

            if (document.Rows.Count > 0)
            {
                flow.Blocks.Add(RowsTable(document, text));
            }

            flow.Blocks.Add(Block(text("doc.internal"), 12));
            return flow;
        }

        /// <summary>The rows as a table: a dark header row, then one row per line.</summary>
        private static Table RowsTable(PrintableDocument document, Func<string, string> text)
        {
            var table = new Table { CellSpacing = 0, FontSize = 12, Margin = new Thickness(0, 4, 0, 12) };
            foreach (var _ in document.ColumnKeys)
            {
                table.Columns.Add(new TableColumn());
            }

            var group = new TableRowGroup();
            var header = new TableRow { Background = new SolidColorBrush(Color.FromRgb(0x11, 0x18, 0x27)), Foreground = Brushes.White };
            foreach (var caption in Headings(document, text))
            {
                header.Cells.Add(new TableCell(new Paragraph(new Run(caption)) { FontWeight = FontWeights.Bold, Margin = new Thickness(0) }) { Padding = new Thickness(6, 4, 6, 4) });
            }

            group.Rows.Add(header);
            foreach (var row in document.Rows)
            {
                var line = new TableRow();
                for (var index = 0; index < document.ColumnKeys.Count; index++)
                {
                    var value = index < row.Length ? row[index] ?? "" : "";
                    line.Cells.Add(new TableCell(new Paragraph(new Run(value)) { Margin = new Thickness(0) })
                    {
                        Padding = new Thickness(6, 3, 6, 3),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(0xD1, 0xD5, 0xDB)),
                        BorderThickness = new Thickness(0, 0, 0, 1)
                    });
                }

                group.Rows.Add(line);
            }

            table.RowGroups.Add(group);
            return table;
        }

        private static string[] Headings(PrintableDocument document, Func<string, string> text)
        {
            var values = new string[document.ColumnKeys.Count];
            for (var index = 0; index < document.ColumnKeys.Count; index++)
            {
                values[index] = text(document.ColumnKeys[index]);
            }

            return values;
        }

        private static Paragraph Block(string value, double size)
        {
            return new Paragraph(new Run(value)) { FontSize = size, Margin = new Thickness(0, 0, 0, 8) };
        }
    }
}
