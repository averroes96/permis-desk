using System;
using System.IO;
using AutoEcole.Application;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AutoEcole.Documents
{
    /// <summary>
    /// The official forms, laid out like the paper ones (Model 01 exam list, Annex 04 training card).
    /// Right to left, Arabic, A4 portrait. Boxes the administration fills by hand are left blank.
    /// </summary>
    public static class OfficialFormsPdf
    {
        private const string Grey = "#E6E6E6";
        private const string Faint = "#777777";
        private const float Line = 1.2f;

        public static void WriteExamList(ExamListForm form, string fontPath, string pdfPath)
        {
            QuestPdfDocuments.Prepare(fontPath);
            EnsureFolder(pdfPath);
            Document.Create(container =>
            {
                foreach (var page in form.Pages)
                {
                    container.Page(sheet =>
                    {
                        sheet.Size(PageSizes.A4);
                        sheet.Margin(10, Unit.Millimetre);
                        sheet.DefaultTextStyle(style => style.FontFamily(QuestPdfDocuments.FontFamilyName).FontSize(11));
                        sheet.Content().ContentFromRightToLeft().Column(column =>
                        {
                            column.Spacing(4, Unit.Millimetre);
                            column.Item().Element(body => ExamListHeader(body, form));
                            column.Item().Background(Grey).Border(Line).PaddingVertical(2, Unit.Millimetre).AlignCenter()
                                .Text("قائمة المترشحين لإمتحان رخصة").FontSize(18).Bold().Underline();
                            column.Item().Element(body => ExamListInfo(body, form));
                            column.Item().Element(body => ExamListTable(body, page));
                            column.Item().PaddingHorizontal(6, Unit.Millimetre).Text(text =>
                            {
                                text.Span("الممرن : ").Bold();
                                text.Span("....................................................");
                            });
                            column.Item().Row(row =>
                            {
                                row.Spacing(6, Unit.Millimetre);
                                row.RelativeItem(1.6f).Element(body => ExamListTally(body, page));
                                row.RelativeItem(1).Element(body => StampBox(body, "ختم وإمضاء المفتش", 34));
                            });
                        });
                    });
                }
            }).GeneratePdf(pdfPath);
        }

        public static void WriteTrainingCard(TrainingCardForm form, string fontPath, string pdfPath)
        {
            QuestPdfDocuments.Prepare(fontPath);
            EnsureFolder(pdfPath);
            Document.Create(container =>
            {
                container.Page(sheet =>
                {
                    sheet.Size(PageSizes.A4);
                    sheet.MarginVertical(14, Unit.Millimetre);
                    sheet.MarginHorizontal(16, Unit.Millimetre);
                    sheet.DefaultTextStyle(style => style.FontFamily(QuestPdfDocuments.FontFamilyName).FontSize(12));
                    sheet.Content().ContentFromRightToLeft().Column(column =>
                    {
                        column.Item().AlignCenter().Text("ملحق رقم 04").Bold();
                        column.Item().PaddingTop(2, Unit.Millimetre).PaddingBottom(4, Unit.Millimetre).AlignCenter()
                            .Text("بطاقة التكوين (ملاحظات) عن المترشحين لنيل رخصة القيادة").FontSize(15).Bold();
                        Field(column, "مدرسة تعليم السياقة :", form.School);
                        Field(column, "الاسم و اللقب :", form.Name);
                        Field(column, "تاريخ و مكان الازدياد :", form.BirthDate);
                        Field(column, "العنوان :", form.Address);
                        Field(column, "تاريخ التسجيل بالمدرسة :", form.RegisteredOn);
                        column.Item().PaddingBottom(2.5f, Unit.Millimetre).Row(row =>
                        {
                            row.Spacing(2, Unit.Millimetre);
                            row.AutoItem().Text("تاريخ تسجيل الملف ب م ن و :").SemiBold();
                            row.ConstantItem(48, Unit.Millimetre).BorderBottom(0.8f).BorderColor(Faint).PaddingHorizontal(2, Unit.Millimetre).Text(form.DelegationFiledOn);
                            row.ConstantItem(4, Unit.Millimetre);
                            row.AutoItem().Text("رقم التسجيل :").SemiBold();
                            row.RelativeItem().BorderBottom(0.8f).BorderColor(Faint).PaddingHorizontal(2, Unit.Millimetre).Text(form.DelegationNumber);
                        });

                        column.Item().PaddingTop(3, Unit.Millimetre).Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(30);
                                columns.RelativeColumn(34);
                                columns.RelativeColumn(36);
                            });
                            table.Header(header =>
                            {
                                foreach (var caption in new[] { "تاريخ الدروس (التطبيقية)", "حصص الدروس (التطبيقية)", "ملاحظات الممتحن عن الامتحان" })
                                {
                                    header.Cell().Border(Line).MinHeight(9, Unit.Millimetre).PaddingHorizontal(2, Unit.Millimetre).AlignMiddle().Text(caption).Bold();
                                }
                            });
                            foreach (var line in form.Rows)
                            {
                                table.Cell().Border(Line).MinHeight(7.5f, Unit.Millimetre).AlignMiddle().AlignCenter().Text(line.Date).FontSize(11);
                                table.Cell().Border(Line).MinHeight(7.5f, Unit.Millimetre).PaddingHorizontal(2, Unit.Millimetre).AlignMiddle().Text(line.Session).FontSize(11);
                                table.Cell().Border(Line).MinHeight(7.5f, Unit.Millimetre).PaddingHorizontal(2, Unit.Millimetre).AlignMiddle().Text(line.Remark).FontSize(11);
                            }
                        });

                        column.Item().PaddingTop(4, Unit.Millimetre).Row(row =>
                        {
                            row.RelativeItem().Text(text =>
                            {
                                text.Span("اسم المدرب : ").Bold();
                                text.Span(form.Instructor.Length > 0 ? form.Instructor : "........................................");
                            });
                            row.ConstantItem(64, Unit.Millimetre).Column(stamp =>
                            {
                                stamp.Item().AlignCenter().Text("ختم و توقيع المدرسة").Bold();
                                stamp.Item().PaddingTop(2, Unit.Millimetre).Height(26, Unit.Millimetre).Border(0.8f).BorderColor(Faint);
                            });
                        });
                    });
                });
            }).GeneratePdf(pdfPath);
        }

        private static void ExamListHeader(IContainer body, ExamListForm form)
        {
            body.Row(row =>
            {
                row.Spacing(6, Unit.Millimetre);
                row.RelativeItem(1).Column(agency =>
                {
                    agency.Item().Background(Grey).Border(Line).Padding(3, Unit.Millimetre).Column(lines =>
                    {
                        lines.Item().AlignCenter().Text("المندوبية الوطنية للأمن في الطرق").Bold();
                        lines.Item().AlignCenter().Text("المندوبية الولائية للأمن في الطرق").Bold();
                        lines.Item().AlignCenter().Text("لولاية " + (form.Wilaya.Length > 0 ? form.Wilaya : "....................")).Bold();
                    });
                    agency.Item().PaddingTop(2, Unit.Millimetre).Text("النموذج رقم 01:").Bold().Underline();
                });
                row.RelativeItem(1.25f).Column(state =>
                {
                    state.Item().AlignCenter().Text("الجمهورية الجزائرية الديمقراطية الشعبية").Bold();
                    state.Item().AlignCenter().Text("وزارة الداخلية والجماعات المحلية والنقل").Bold();
                    state.Item().PaddingTop(3, Unit.Millimetre).AlignCenter().Width(70, Unit.Millimetre).Element(stamp => StampBox(stamp, "ختم مدرسة تعليم السياقة", 26));
                });
            });
        }

        private static void ExamListInfo(IContainer body, ExamListForm form)
        {
            body.Background(Grey).Border(Line).PaddingVertical(2.5f, Unit.Millimetre).PaddingHorizontal(5, Unit.Millimetre).Column(info =>
            {
                info.Spacing(1.5f, Unit.Millimetre);
                info.Item().Row(row =>
                {
                    row.RelativeItem(1.2f).Element(cell => Labelled(cell, "مركز الإمتحان : ", form.Centre));
                    row.RelativeItem(1).Element(cell => Labelled(cell, "تاريخ الإيداع : ", form.DepositDate));
                    row.RelativeItem(1).Element(cell => Labelled(cell, "تاريخ الإمتحان : ", form.ExamDate));
                });
                info.Item().Element(cell => Labelled(cell, "إسم ولقب المفتش : ",
                    form.Inspector.Length > 0 ? form.Inspector : "......................................................"));
            });
        }

        private static void ExamListTable(IContainer body, ExamListPage page)
        {
            body.Row(row =>
            {
                row.ConstantItem(10, Unit.Millimetre).Border(Line).AlignCenter().AlignMiddle().RotateLayoutCounterclockwise()
                    .Text(page.SideLabel).FontSize(14).Bold();
                row.RelativeItem().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        foreach (var width in new[] { 7f, 13f, 25f, 13f, 7f, 13f, 12f, 10f })
                        {
                            columns.RelativeColumn(width);
                        }
                    });
                    var captions = new[] { "الرقم", "رقم التسجيل", "اللقب والإسم", "تاريخ الميلاد", "الصنف", "طبيعة الإمتحان", "تاريخ آخر إمتحان", "النتيجة" };
                    for (var index = 0; index < captions.Length; index++)
                    {
                        table.Cell().Row(1).Column((uint)index + 1).Background(Grey).Border(Line).MinHeight(7.5f, Unit.Millimetre)
                            .AlignCenter().AlignMiddle().Text(captions[index]).FontSize(10.5f).Bold();
                    }

                    for (var index = 0; index < page.Rows.Count; index++)
                    {
                        var line = page.Rows[index];
                        var at = (uint)index + 2;
                        Cell(table, at, 1).Text(line.Number).FontSize(10.5f).Bold();
                        Cell(table, at, 2).Text(line.FileNumber).FontSize(10.5f);
                        table.Cell().Row(at).Column(3).Border(Line).MinHeight(7.2f, Unit.Millimetre).PaddingHorizontal(2, Unit.Millimetre)
                            .AlignMiddle().AlignRight().Text(line.Name).FontSize(10.5f);
                        Cell(table, at, 4).Text(line.BirthDate).FontSize(10.5f);
                        Cell(table, at, 6).Text(line.Exam).FontSize(10.5f);
                        Cell(table, at, 7).Text(line.LastExam).FontSize(10.5f);
                        Cell(table, at, 8).Text(line.Result).FontSize(10.5f).Bold();
                    }

                    // One category for the whole list, written once across the rows as on the paper form.
                    table.Cell().Row(2).Column(5).RowSpan((uint)Math.Max(1, page.Rows.Count)).Border(Line)
                        .AlignCenter().AlignMiddle().Text(page.CategoryCode).FontSize(14).Bold();
                });
            });
        }

        private static void ExamListTally(IContainer body, ExamListPage page)
        {
            body.Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(30);
                    columns.RelativeColumn(17.5f);
                    columns.RelativeColumn(17.5f);
                    columns.RelativeColumn(17.5f);
                    columns.RelativeColumn(17.5f);
                });
                table.Cell().Row(1).Column(1).RowSpan(2).Element(cell => Heading(cell, "طبيعة الإمتحان"));
                table.Cell().Row(1).Column(2).ColumnSpan(2).Element(cell => Heading(cell, "عدد المترشحين الممتحنين"));
                table.Cell().Row(1).Column(4).ColumnSpan(2).Element(cell => Heading(cell, "عدد المترشحين الناجحين"));
                table.Cell().Row(2).Column(2).Element(cell => Heading(cell, "ذكر"));
                table.Cell().Row(2).Column(3).Element(cell => Heading(cell, "أنثى"));
                table.Cell().Row(2).Column(4).Element(cell => Heading(cell, "ذكر"));
                table.Cell().Row(2).Column(5).Element(cell => Heading(cell, "أنثى"));
                for (var index = 0; index < page.Tally.Count; index++)
                {
                    var tally = page.Tally[index];
                    var at = (uint)index + 3;
                    table.Cell().Row(at).Column(1).Border(Line).MinHeight(7, Unit.Millimetre).PaddingHorizontal(2, Unit.Millimetre)
                        .AlignMiddle().AlignRight().Text(tally.Label).Bold();
                    var values = new[] { tally.ExaminedMen, tally.ExaminedWomen, tally.PassedMen, tally.PassedWomen };
                    for (var column = 0; column < values.Length; column++)
                    {
                        var text = Cell(table, at, (uint)column + 2).Text(values[column]);
                        if (tally.IsTotal)
                        {
                            text.Bold();
                        }
                    }
                }
            });
        }

        private static void Heading(IContainer cell, string caption)
        {
            cell.Background(Grey).Border(Line).MinHeight(7, Unit.Millimetre).AlignCenter().AlignMiddle().Text(caption).Bold();
        }

        private static IContainer Cell(TableDescriptor table, uint row, uint column)
        {
            return table.Cell().Row(row).Column(column).Border(Line).MinHeight(7.2f, Unit.Millimetre).AlignCenter().AlignMiddle();
        }

        private static void Labelled(IContainer cell, string label, string value)
        {
            cell.Text(text =>
            {
                text.Span(label).Bold();
                text.Span(value);
            });
        }

        private static void StampBox(IContainer body, string caption, float heightMillimetres)
        {
            body.Height(heightMillimetres, Unit.Millimetre).Border(0.8f).BorderColor(Faint).PaddingBottom(1.5f, Unit.Millimetre)
                .AlignBottom().AlignCenter().Text(caption).FontSize(8.5f).FontColor(Faint);
        }

        private static void Field(ColumnDescriptor column, string label, string value)
        {
            column.Item().PaddingBottom(2.5f, Unit.Millimetre).Row(row =>
            {
                row.Spacing(2, Unit.Millimetre);
                row.AutoItem().Text(label).SemiBold();
                row.RelativeItem().BorderBottom(0.8f).BorderColor(Faint).PaddingHorizontal(2, Unit.Millimetre).Text(value);
            });
        }

        private static void EnsureFolder(string pdfPath)
        {
            var directory = Path.GetDirectoryName(pdfPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }
    }
}
