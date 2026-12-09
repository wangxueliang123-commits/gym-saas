using FluentAssertions;
using Gym.Desktop.Services;

namespace Gym.Domain.Tests;

public class DesktopLogicTests
{
    [Fact]
    public void Receipt_lists_lines_and_total()
    {
        var text = ReceiptFormatter.Format(new ReceiptDocument(
            "旗舰店",
            "开卡",
            "O1",
            new DateTime(2026, 12, 9, 10, 0, 0),
            [new ReceiptLine("年卡", 1, 100m)],
            80m,
            "现金"));
        text.Should().Contain("旗舰店");
        text.Should().Contain("年卡 x1  100.00");
        text.Should().Contain("合计 80.00  现金");
    }

    [Fact]
    public async Task Offline_queue_keeps_failed_checkins_and_syncs_the_rest()
    {
        var path = Path.Combine(Path.GetTempPath(), "gym-offline-" + Guid.NewGuid().ToString("N") + ".json");
        var store = new OfflineCheckinStore(path);
        var gate = new SimulatedGate();
        var workflow = new CheckinWorkflow(gate, store);

        var queued = await workflow.CheckinAsync(_ => throw new HttpRequestException("offline"), "qrcode", "EC123");
        queued.Queued.Should().BeTrue();
        store.Load().Should().ContainSingle(item => item.Credential == "EC123");
        gate.OpenCount.Should().Be(0);

        var act = async () => await workflow.CheckinAsync(_ => throw new DeskApiException(404, "会员不存在"), "manual", "13800000000");
        await act.Should().ThrowAsync<DeskApiException>();
        store.Load().Should().ContainSingle();

        var online = await workflow.CheckinAsync(_ => Task.FromResult(new DeskCheckinResult(1, "张三", "年卡", true)), "card", "C1");
        online.Queued.Should().BeFalse();
        online.Result!.MemberName.Should().Be("张三");
        gate.OpenCount.Should().Be(1);

        store.Enqueue(new OfflineCheckin("keep", "manual", "13900000000", DateTime.UtcNow));
        var synced = await OfflineCheckinSync.PushAsync(store, (item, _) =>
            item.Credential == "13900000000"
                ? throw new HttpRequestException("still down")
                : Task.CompletedTask);
        synced.Should().Be(1);
        store.Load().Should().ContainSingle(item => item.Credential == "13900000000");
    }

    [Fact]
    public async Task Card_reader_and_printer_are_simulated()
    {
        var reader = new SimulatedCardReader();
        string? scanned = null;
        reader.Scanned += (_, value) => scanned = value;
        reader.SimulateInput("  C100 ");
        scanned.Should().Be("C100");

        var printer = new SimulatedReceiptPrinter();
        await printer.PrintAsync("小票");
        printer.LastReceipt.Should().Be("小票");
    }
}
