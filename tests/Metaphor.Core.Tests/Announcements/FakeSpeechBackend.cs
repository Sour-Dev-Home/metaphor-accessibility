using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>A speech backend that records what it was asked to say and answers with <see cref="Status"/>.</summary>
internal sealed class FakeSpeechBackend(string name) : ISpeechBackend
{
    public string Name => name;
    public int Status { get; set; }
    public int? OutputStatus { get; set; }
    public bool Throws { get; set; }
    public bool Disposed { get; private set; }
    public int OutputCalls { get; private set; }
    public int Stops { get; private set; }
    public List<string> Said { get; } = [];
    public List<FakeSpeechBackend> Copies { get; } = [];

    public FakeSpeechBackend FreshCopy()
    {
        var copy = new FakeSpeechBackend(name) { Status = Status, OutputStatus = OutputStatus };
        Copies.Add(copy);
        return copy;
    }

    public int Output(string text, bool interrupt)
    {
        OutputCalls++;
        return OutputStatus ?? Speak(text, interrupt);
    }

    public int Speak(string text, bool interrupt)
    {
        if (Throws)
        {
            throw new InvalidOperationException();
        }
        Said.Add(text);
        return Status;
    }

    public int StopSpeaking()
    {
        if (Throws)
        {
            throw new InvalidOperationException();
        }
        Stops++;
        return Status;
    }

    public bool? Speaking { get; set; }

    public bool? IsSpeaking() => Throws ? throw new InvalidOperationException() : Speaking;

    public bool DisposeThrows { get; set; }

    public void Dispose()
    {
        Disposed = true;
        if (DisposeThrows)
        {
            throw new InvalidOperationException();
        }
    }
}
