namespace CrimeCity.Classes;

public class Buffer(string name)
{
    private readonly ITts? _tts = GameSystems.Provider.GetRequiredService<ITts>();
    public readonly string Name = name;
    public readonly List<string> BufferMessages = new();
    private int _currentIndex;

    public void AddMessage(string message)
    {
        BufferMessages.Add(message);
    }
    public void Navigate(int toIndex, bool exact = false)
    {
        if (BufferMessages.Count <= 0)
            return;
        int actualIndex = Math.Clamp(_currentIndex + toIndex, 0, BufferMessages.Count - 1);
        _currentIndex = actualIndex;
        string text = BufferMessages[actualIndex];
        _tts?.Speak(text);
    }
}

public enum MessageBuffer
{
    All,
    Notifications,
}

public class Buffers
{
    private readonly ITts _tts;
    private readonly Buffer[] _buffers = Enum.GetValues<MessageBuffer>().Select(buffer => new Buffer(buffer.ToString())).ToArray();
    public IReadOnlyList<Buffer> BufferList => _buffers;
    public int CurrentIndex;
    public Buffer CurrentBuffer => _buffers[CurrentIndex];

    public Buffers(ITts tts)
    {
        _tts = tts;
    }

    public void LogToBuffer(string text, MessageBuffer buffer)
    {
        _buffers[(int)buffer].AddMessage(text);
        if (buffer is not MessageBuffer.All)
            _buffers[(int)MessageBuffer.All].AddMessage(text);
    }

    public void NavigateBuffers(int toIndex, bool exact = false)
    {
        CurrentIndex = Math.Clamp(CurrentIndex + toIndex, 0, _buffers.Length - 1);
        _tts.Speak($"{CurrentBuffer.Name}. {CurrentBuffer.BufferMessages.Count} messages.");
    }

    public void NavigateBufferMessages(int toIndex, bool exact = false)
    {
        if (CurrentBuffer.BufferMessages.Count == 0)
            return;
        CurrentBuffer.Navigate(toIndex, exact);
    }
}