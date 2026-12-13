using System.Net;
using System.Text.RegularExpressions;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace DoorWebApp.Contracts
{
    /// <summary>
    /// 把契約 HTML（ContractRenderer 產生的固定版本）轉成 PDF，供下載與 Email 寄送。
    /// 範本結構固定：h1~h4、p（class: subtitle / example / check / meta）、table.fee，紀錄欄位為 span.rec（粗體）。
    /// 字型沿用系統的「Microsoft JhengHei」，與關帳報表 PDF 相同。
    /// </summary>
    public static class ContractPdf
    {
        private const string FontFamily = "Microsoft JhengHei";

        private static readonly Regex BlockRx = new(
            @"<(?<tag>h1|h2|h3|h4|p)(?:\s+class=""(?<cls>[^""]*)"")?>(?<inner>.*?)</\k<tag>>|<table class=""fee"">(?<table>.*?)</table>",
            RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex RecRx = new(@"<span class=""rec"" data-rec=""\w+"">(?<v>.*?)</span>", RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex RowRx = new(@"<tr>(?<r>.*?)</tr>", RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex CellRx = new(@"<t(?<h>[hd])>(?<c>.*?)</t[hd]>", RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex TagRx = new(@"<[^>]+>", RegexOptions.Compiled);

        static ContractPdf()
        {
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public static byte[] Render(string html)
        {
            var bodyStart = html.IndexOf("<body>", StringComparison.Ordinal);
            var bodyEnd = html.LastIndexOf("</body>", StringComparison.Ordinal);
            var body = bodyStart >= 0 && bodyEnd > bodyStart ? html[(bodyStart + 6)..bodyEnd] : html;

            return Document.Create(doc => doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.8f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontFamily(FontFamily).FontSize(10).LineHeight(1.45f));

                page.Content().Column(col =>
                {
                    col.Spacing(3);
                    foreach (Match m in BlockRx.Matches(body))
                    {
                        if (m.Groups["table"].Success) { RenderTable(col, m.Groups["table"].Value); continue; }

                        var tag = m.Groups["tag"].Value;
                        var cls = m.Groups["cls"].Value;
                        var inner = m.Groups["inner"].Value;

                        switch (tag)
                        {
                            case "h1":
                                col.Item().AlignCenter().Text(Plain(inner)).FontSize(16).Bold();
                                break;
                            case "h2":
                                col.Item().PaddingTop(12).BorderBottom(1).PaddingBottom(3).Text(Plain(inner)).FontSize(13).Bold();
                                break;
                            case "h3":
                                col.Item().PaddingTop(8).Text(Plain(inner)).FontSize(11.5f).Bold();
                                break;
                            case "h4":
                                col.Item().PaddingTop(6).Text(Plain(inner)).FontSize(10.5f).Bold();
                                break;
                            default:
                                RenderParagraph(col, cls, inner);
                                break;
                        }
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(8).FontColor(Colors.Grey.Darken1));
                    t.Span("補習服務契約書　第 ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                    t.Span(" 頁");
                });
            })).GeneratePdf();
        }

        private static void RenderParagraph(ColumnDescriptor col, string cls, string inner)
        {
            var item = col.Item();
            if (cls == "subtitle")
            {
                item.AlignCenter().Text(Plain(inner)).FontColor(Colors.Grey.Darken2);
                return;
            }
            if (cls == "example")
                item = item.Background(Colors.Grey.Lighten4).BorderLeft(3).BorderColor(Colors.Grey.Lighten1).Padding(5);

            item.Text(t =>
            {
                if (cls == "meta") t.DefaultTextStyle(x => x.FontSize(8).FontColor(Colors.Grey.Darken2));
                else t.Justify();
                Rich(t, inner);
            });
        }

        private static void RenderTable(ColumnDescriptor col, string tableHtml)
        {
            col.Item().PaddingVertical(4).Table(table =>
            {
                table.ColumnsDefinition(c => { c.RelativeColumn(2); c.RelativeColumn(3); });
                foreach (Match row in RowRx.Matches(tableHtml))
                {
                    foreach (Match cell in CellRx.Matches(row.Groups["r"].Value))
                    {
                        var isHeader = cell.Groups["h"].Value == "h";
                        var c = table.Cell().Border(0.5f).BorderColor(Colors.Grey.Medium);
                        if (isHeader) c = c.Background(Colors.Grey.Lighten3);
                        c.Padding(4).Text(t =>
                        {
                            if (isHeader) t.DefaultTextStyle(x => x.Bold());
                            Rich(t, cell.Groups["c"].Value);
                        });
                    }
                }
            });
        }

        /// <summary>一般文字 + span.rec（粗體）的混排。</summary>
        private static void Rich(TextDescriptor t, string inner)
        {
            var pos = 0;
            foreach (Match rec in RecRx.Matches(inner))
            {
                if (rec.Index > pos) t.Span(Plain(inner[pos..rec.Index]));
                t.Span(Plain(rec.Groups["v"].Value)).Bold();
                pos = rec.Index + rec.Length;
            }
            if (pos < inner.Length) t.Span(Plain(inner[pos..]));
        }

        private static string Plain(string html) => WebUtility.HtmlDecode(TagRx.Replace(html, ""));
    }
}
