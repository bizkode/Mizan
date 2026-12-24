using System.Text;
using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.Core.Receipts;
using Mizan.Core.Reports;
using Mizan.Core.Settings;

namespace Mizan.SelfCheck;

/// <summary>PDF output, CSV safety and the settings/paths files.</summary>
static class DocumentChecks
{
    public static void Run(string assets)
    {
        Check.Section("Documents and files");
        var pdfAssets = new TestPdfAssets(assets);

        Check.Run("receipt PDFs are produced for A4 and 80 mm paper, in English and Amharic", () =>
        {
            var company = new CompanySettings { CompanyName = "RIFT VALLEY MILLS", Location = "ADAMA ETHIOPIA", PhoneNumbers = "0911232549" };
            var t = new WeighingTicket
            {
                TicketNr = 12, LicensePlateSnapshot = "AA 123", CustomerNameSnapshot = "አልፋ ደንበኛ", MaterialNameSnapshot = "ስንዴ",
                FirstWeightKg = 38000, SecondWeightKg = 14000, NetWeightKg = 24000, EnterDateTime = new DateTime(2026, 11, 30, 21, 5, 0),
                ExitDateTime = new DateTime(2026, 11, 30, 21, 40, 0), Status = TicketStatus.Completed, OperatorName = "Sara"
            };
            foreach (var tr in new[] { Localizer.English, Localizer.Amharic })
            {
                ReceiptModel m = ReceiptFormatter.Build(t, company, tr);
                foreach (bool thermal in new[] { false, true })
                {
                    byte[] pdf = ReceiptPdf.Build(m, thermal, pdfAssets.Fonts, pdfAssets.LogoJpeg);
                    Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));
                    Assert.True(pdf.Length > 20000, "fonts are embedded (" + pdf.Length + " bytes)");
                    Assert.Contains("%%EOF", Encoding.ASCII.GetString(pdf, pdf.Length - 20, 20));
                }
            }
        });

        Check.Run("the receipt layout has no barcode and no fee, and ends with the developer credit + Telegram link", () =>
        {
            var m = new ReceiptModel { CompanyName = "X", Location = "Y", TelLine = "Tel", Weighing1 = "1", Weighing2 = "2", Net = "3", DealerCaption = "D", DriverCaption = "R" };
            var canvas = new RecordingCanvas();
            ReceiptSlipLayout.Draw(canvas, m, "DEALER", compact: false, 0, 0, 400, null);
            string all = string.Join("\n", canvas.Texts);
            Assert.Contains("Developed by Papi: +251924939752", all);
            Assert.Contains("t.me/bekaloo", all);
            Assert.NotContains("barcode", all);
            Assert.NotContains("fee", all);
            Assert.True(canvas.Texts.ToList().FindIndex(x => x.Contains("t.me/bekaloo")) > canvas.Texts.ToList().FindIndex(x => x == "3"), "credit is below the net weight");
            Assert.True(canvas.Polygons + canvas.Circles > 0, "the Telegram icon is drawn");
        });

        Check.Run("the receipt shows the operator who took the 2nd weighing, not the one of the 1st", () =>
        {
            var company = new CompanySettings { CompanyName = "RIFT VALLEY", Location = "ADAMA", PhoneNumbers = "0911" };
            var t = new WeighingTicket
            {
                TicketNr = 9, LicensePlateSnapshot = "AA 9", CustomerNameSnapshot = "Acme", MaterialNameSnapshot = "Wheat",
                FirstWeightKg = 30000, SecondWeightKg = 10000, NetWeightKg = 20000, Status = TicketStatus.Completed,
                FirstOperatorName = "Abel First", SecondOperatorName = "Sara Second", OperatorName = "Sara Second"
            };
            ReceiptModel m = ReceiptFormatter.Build(t, company, Localizer.English);
            string operatorRow = m.Fields.First(f => f.Key == Localizer.English.Get("receipt.operator")).Value;
            Assert.Equal("Sara Second", operatorRow);
            Assert.False(m.Fields.Any(f => f.Value.Contains("Abel")), "the 1st operator is not on the receipt");
        });

        Check.Run("A4 sheet: two slips with a wide tear gap and the dashed cut line in the middle of the page", () =>
        {
            var m = new ReceiptModel { CompanyName = "X", Location = "Y", TelLine = "Tel", Weighing1 = "1", Weighing2 = "2", Net = "3" };
            var canvas = new RecordingCanvas();
            const double pageW = 595.28, pageH = 841.89;
            ReceiptSheetLayout.Draw(canvas, pageW, pageH, new[] { (m, "DEALER"), (m, "DRIVER") }, null);

            var cut = canvas.Items.Single(i => i.Kind == "dashed");
            Assert.Near(pageH / 2, cut.Y, 0.5);
            var above = canvas.Items.Where(i => i.Kind == "text" && i.Order < cut.Order).ToList();
            var below = canvas.Items.Where(i => i.Kind == "text" && i.Order > cut.Order).ToList();
            Assert.True(above.Count > 5 && below.Count > 5, "both slips are drawn");
            double gap = below.Min(i => i.Y) - above.Max(i => i.Y + canvas.LineHeight(i.Size));
            Assert.True(gap >= ReceiptSheetLayout.TearGap - 1, "gap between the slips is " + gap + " pt");
            Assert.True(ReceiptSheetLayout.TearGap >= 56, "at least 2 cm to tear along");
            Assert.True(above.Concat(below).All(i => i.Y > 0 && i.Y < pageH), "nothing runs off the page");
        });

        Check.Run("batch receipts: every receipt once, no dealer/driver caption, two per A4 page", () =>
        {
            var company = new CompanySettings { CompanyName = "RIFT VALLEY", Location = "ADAMA", PhoneNumbers = "0911" };
            var models = Enumerable.Range(1, 5).Select(i => ReceiptFormatter.Build(new WeighingTicket
            {
                TicketNr = i, LicensePlateSnapshot = "AA " + i, CustomerNameSnapshot = "Acme", MaterialNameSnapshot = "Wheat",
                FirstWeightKg = 30000, SecondWeightKg = 10000, NetWeightKg = 20000, Status = TicketStatus.Completed, OperatorName = "Sara"
            }, company, Localizer.English)).ToList();

            // the layout draws no caption line for an empty caption
            var canvas = new RecordingCanvas();
            ReceiptSlipLayout.Draw(canvas, models[0], "", compact: false, 0, 0, 400, null);
            Assert.False(canvas.Items.Any(i => i.Text == models[0].DealerCaption || i.Text == models[0].DriverCaption), "no caption on a batch slip");

            Assert.Equal(3, PageCount(ReceiptPdf.BuildBatch(models, false, pdfAssets.Fonts, pdfAssets.LogoJpeg)));   // 5 receipts, 2 per sheet -> 3 pages
            Assert.Equal(5, PageCount(ReceiptPdf.BuildBatch(models, true, pdfAssets.Fonts, pdfAssets.LogoJpeg)));    // 80 mm: one receipt per page
            Assert.Equal(1, PageCount(ReceiptPdf.Build(models[0], false, pdfAssets.Fonts, pdfAssets.LogoJpeg)));     // a normal receipt: dealer + driver copy on one A4 page
            Assert.Equal(2, PageCount(ReceiptPdf.Build(models[0], true, pdfAssets.Fonts, pdfAssets.LogoJpeg)));      // 80 mm: dealer copy, then driver copy
        });

        Check.Run("report PDF (search-results scope) renders in both languages", () =>
        {
            var list = new List<WeighingTicket>();
            for (int i = 0; i < 120; i++)
                list.Add(new WeighingTicket
                {
                    TicketNr = 1000 + i, LicensePlateSnapshot = "AA " + i, CustomerNameSnapshot = i % 2 == 0 ? "Acme Mills" : "አልፋ ደንበኛ", MaterialNameSnapshot = "Wheat",
                    FirstWeightKg = 30000, SecondWeightKg = 12000, NetWeightKg = 18000, Status = TicketStatus.Completed, TransactionType = TransactionTypes.Inbound,
                    EnterDateTime = new DateTime(2026, 11, 30, 9, 5, 0), ExitDateTime = new DateTime(2026, 11, 30, 21, 40, 0), OperatorName = "Sara"
                });
            var sum = new TicketSummary { TicketCount = 120, CompletedCount = 120, TotalNetKg = 18000 * 120, InboundNetKg = 18000 * 120 };
            foreach (var tr in new[] { Localizer.English, Localizer.Amharic })
            {
                var info = new ReportInfo { CompanyName = "RIFT VALLEY MILLS", ScopeText = tr.Get("report.scope_search"), GeneratedAt = new DateTime(2026, 11, 30, 21, 5, 0) };
                info.Criteria.Add(tr.Format("report.criteria.customer", "Acme"));
                byte[] pdf = TicketReportPdf.Build(list, sum, info, tr, pdfAssets.Fonts, pdfAssets.LogoJpeg);
                Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));
                string text = Encoding.Latin1.GetString(pdf);
                Assert.True(System.Text.RegularExpressions.Regex.Matches(text, "/Type /Page\\b").Count >= 2, "120 rows need several pages");
            }
        });

        Check.Run("CSV cells cannot run as spreadsheet formulas and are quoted correctly", () =>
        {
            Assert.Equal("'=SUM(A1)", TicketCsvExporter.Cell("=SUM(A1)"));
            Assert.Equal("'-5", TicketCsvExporter.Cell("-5"));
            Assert.Equal("\"a,b\"", TicketCsvExporter.Cell("a,b"));
            Assert.Equal("\"say \"\"hi\"\"\"", TicketCsvExporter.Cell("say \"hi\""));
            Assert.Equal("", TicketCsvExporter.Cell(null));
            var sw = new StringWriter();
            TicketCsvExporter.Write(sw, new[] { new WeighingTicket { TicketNr = 5, LicensePlateSnapshot = "AA 1", CustomerNameSnapshot = "አልፋ", FirstWeightKg = 10, Status = TicketStatus.Open } }, Localizer.Amharic);
            Assert.Contains("አልፋ", sw.ToString());
        });

        Check.Run("settings file: missing, damaged or hand-edited values never stop the program", () =>
        {
            string dir = Path.Combine(Path.GetTempPath(), "awb_settings_" + Guid.NewGuid().ToString("N"));
            try
            {
                var paths = new AppPaths(dir); paths.EnsureCreated();
                var store = new SettingsStore(paths.SettingsFile);
                Assert.Equal(9600, store.Load().Serial.BaudRate);                    // no file yet: defaults
                File.WriteAllText(paths.SettingsFile, "{ this is not json");
                Assert.Equal(9600, store.Load().Serial.BaudRate);                    // damaged file: defaults
                File.WriteAllText(paths.SettingsFile, "{\"Serial\":{\"BaudRate\":7,\"DataBits\":99,\"StopBits\":42},\"Reading\":{\"StableSamples\":-3}}");
                AppSettings s = store.Load();
                Assert.Equal(9600, s.Serial.BaudRate);
                Assert.Equal(8, s.Serial.DataBits);
                Assert.Equal(SerialStopBits.One, s.Serial.StopBits);
                Assert.Equal(1, s.Reading.StableSamples);
                s.Serial.BaudRate = 38400; store.Save(s);
                Assert.Equal(38400, store.Load().Serial.BaudRate);
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        });

        Check.Run("the data folder can be chosen with --data (portable use, tests) and defaults to a shared folder name", () =>
        {
            string dir = Path.Combine(Path.GetTempPath(), "awb_paths_" + Guid.NewGuid().ToString("N"));
            AppPaths p = AppPaths.Resolve(new[] { "--data", dir });
            Assert.Equal(Path.GetFullPath(dir), p.Root);
            Assert.Equal(Path.Combine(Path.GetFullPath(dir), "weighbridge.db"), p.DatabaseFile);
            Assert.Equal("Mizan", AppPaths.FolderName);
        });
    }

    /// <summary>The number of pages a PDF declares (read from its page tree).</summary>
    static int PageCount(byte[] pdf)
    {
        var m = System.Text.RegularExpressions.Regex.Match(Encoding.Latin1.GetString(pdf), @"/Type /Pages /Count (\d+)");
        Assert.True(m.Success, "page tree not found");
        return int.Parse(m.Groups[1].Value);
    }
}

/// <summary>Remembers what a slip draws so a check can inspect it without a PDF or a printer.</summary>
sealed class RecordingCanvas : IReceiptCanvas
{
    public List<string> Texts { get; } = new();
    /// <summary>Everything drawn, in drawing order.</summary>
    public List<(int Order, string Kind, string Text, double Y, double Size)> Items { get; } = new();
    public int Polygons, Circles, Lines, Logos;
    public double MeasureText(string text, double size, bool bold) => text.Length * size * 0.5;
    public double LineHeight(double size) => size * 1.25;
    public void DrawText(string text, double x, double y, double size, bool bold) { Texts.Add(text); Items.Add((Items.Count, "text", text, y, size)); }
    public void DrawLine(double x1, double y1, double x2, double y2, double thickness, bool dashed) { Lines++; Items.Add((Items.Count, dashed ? "dashed" : "line", "", y1, 0)); }
    public void DrawLogo(double x, double y, double w, double h) => Logos++;
    public void FillCircle(double cx, double cy, double r, uint rgb) => Circles++;
    public void FillPolygon(IReadOnlyList<(double X, double Y)> points, uint rgb) => Polygons++;
}
