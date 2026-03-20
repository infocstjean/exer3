using System.Text;

namespace Exer3;

public sealed class Repl(string prompt = "> ") {
    private readonly string _prompt = prompt;
    private readonly Dictionary<string, Func<ReplContext, Task>> _commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _consoleLock = new();

    public void Add(string name, Func<ReplContext, Task> handler) {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Command name cannot be empty.", nameof(name));

        if (name.Any(char.IsWhiteSpace))
            throw new ArgumentException("Command name cannot contain spaces.", nameof(name));

        ArgumentNullException.ThrowIfNull(handler);
        _commands[name] = handler;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default) {
        bool exitRequested = false;
        ConsoleCancelEventHandler? cancelHandler = null;

        if (!Console.IsInputRedirected) {
            cancelHandler = (_, e) => {
                e.Cancel = true;
                exitRequested = true;
            };

            Console.CancelKeyPress += cancelHandler;
        }

        try {
            while (!exitRequested && !cancellationToken.IsCancellationRequested) {
                if (!TryWrite(_prompt))
                    break;

                string? line;
                try {
                    line = Console.ReadLine();
                } catch (InvalidOperationException) {
                    break;
                } catch (IOException) {
                    break;
                }

                if (line is null)
                    break;

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                ParsedInput parsed;
                try {
                    parsed = Parse(line);
                } catch (FormatException ex) {
                    TryWriteLine($"Parse error: {ex.Message}");
                    continue;
                }

                if (!_commands.TryGetValue(parsed.Command, out var handler)) {
                    TryWriteLine($"Unknown command: {parsed.Command}");
                    continue;
                }

                var ctx = new ReplContext(
                    rawLine: line,
                    args: parsed.Args,
                    cancellationToken: cancellationToken,
                    requestExit: () => exitRequested = true,
                    write: TryWrite,
                    writeLine: TryWriteLine);

                try {
                    await handler(ctx);
                } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                    break;
                } catch (Exception ex) {
                    TryWriteLine($"Error: {ex.Message}");
                }
            }
        } finally {
            if (cancelHandler is not null)
                Console.CancelKeyPress -= cancelHandler;
        }
    }

    private bool TryWrite(string text) {
        try {
            lock (_consoleLock) {
                Console.Write(text);
            }

            return true;
        } catch (IOException) {
            return false;
        } catch (ObjectDisposedException) {
            return false;
        }
    }

    private bool TryWriteLine(string text) => TryWrite(text + Environment.NewLine);

    private static ParsedInput Parse(string line) {
        var parts = SplitArguments(line);

        if (parts.Count == 0)
            throw new FormatException("Empty command.");

        return new ParsedInput(parts[0], [.. parts.Skip(1)]);
    }

    private static List<string> SplitArguments(string input) {
        var result = new List<string>();
        var current = new StringBuilder();

        bool inQuotes = false;
        bool escaping = false;

        foreach (char ch in input) {
            if (escaping) {
                current.Append(ch);
                escaping = false;
                continue;
            }

            if (ch == '\\') {
                escaping = true;
                continue;
            }

            if (ch == '"') {
                inQuotes = !inQuotes;
                continue;
            }

            if (char.IsWhiteSpace(ch) && !inQuotes) {
                if (current.Length > 0) {
                    result.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(ch);
        }

        if (escaping)
            current.Append('\\');

        if (inQuotes)
            throw new FormatException("Unterminated quote.");

        if (current.Length > 0)
            result.Add(current.ToString());

        return result;
    }

    private sealed record ParsedInput(string Command, IReadOnlyList<string> Args);
}

public sealed class ReplContext {
    private readonly Action _requestExit;
    private readonly Func<string, bool> _write;
    private readonly Func<string, bool> _writeLine;

    internal ReplContext(
        string rawLine,
        IReadOnlyList<string> args,
        CancellationToken cancellationToken,
        Action requestExit,
        Func<string, bool> write,
        Func<string, bool> writeLine) {
        RawLine = rawLine;
        Args = args;
        CancellationToken = cancellationToken;
        _requestExit = requestExit;
        _write = write;
        _writeLine = writeLine;
    }

    public string RawLine { get; }
    public IReadOnlyList<string> Args { get; }
    public CancellationToken CancellationToken { get; }

    public Task WriteAsync(string text) {
        _write(text);
        return Task.CompletedTask;
    }

    public Task WriteLineAsync(string text) {
        _writeLine(text);
        return Task.CompletedTask;
    }

    public void Exit() => _requestExit();
}
