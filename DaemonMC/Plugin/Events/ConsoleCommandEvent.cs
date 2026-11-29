namespace DaemonMC.Plugin.Events;

public class ConsoleCommandEvent(string line) : Event {

    private string Line { get; } = line;

    public string GetLine() {
        return Line;
    }

    public string[] GetArgs() {
        return Line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}
