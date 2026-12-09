namespace Gym.Desktop.Services;

public sealed record ReceiptLine(string Name, int Qty, decimal Amount);

public sealed record ReceiptDocument(string StoreName, string Title, string OrderNo, DateTime At, IReadOnlyList<ReceiptLine> Lines, decimal Paid, string Channel);

public static class ReceiptFormatter
{
    public static string Format(ReceiptDocument document)
    {
        var lines = new List<string>
        {
            document.StoreName,
            document.Title,
            new string('-', 32),
            document.At.ToString("yyyy-MM-dd HH:mm:ss"),
            "单号 " + document.OrderNo
        };
        foreach (var line in document.Lines)
            lines.Add($"{line.Name} x{line.Qty}  {line.Amount:0.00}");
        lines.Add(new string('-', 32));
        lines.Add($"合计 {document.Paid:0.00}  {document.Channel}");
        lines.Add("谢谢光临");
        return string.Join(Environment.NewLine, lines);
    }
}
