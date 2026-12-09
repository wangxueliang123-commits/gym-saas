namespace Gym.Desktop.Services;

public interface IGateDevice
{
    string Name { get; }
    int OpenCount { get; }
    Task OpenAsync(CancellationToken cancellationToken = default);
}

public interface ICardReader
{
    event EventHandler<string>? Scanned;
    void SimulateInput(string value);
}

public interface IReceiptPrinter
{
    string? LastReceipt { get; }
    Task PrintAsync(string text, CancellationToken cancellationToken = default);
}

public sealed class SimulatedGate : IGateDevice
{
    public string Name => "simulated-gate";
    public int OpenCount { get; private set; }

    public Task OpenAsync(CancellationToken cancellationToken = default)
    {
        OpenCount++;
        return Task.CompletedTask;
    }
}

public sealed class SimulatedCardReader : ICardReader
{
    public event EventHandler<string>? Scanned;

    public void SimulateInput(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            Scanned?.Invoke(this, value.Trim());
    }
}

public sealed class SimulatedReceiptPrinter : IReceiptPrinter
{
    public string? LastReceipt { get; private set; }

    public Task PrintAsync(string text, CancellationToken cancellationToken = default)
    {
        LastReceipt = text;
        return Task.CompletedTask;
    }
}
