namespace Exer3;

public class Program {
    public static async Task Main() {
        var repl = new Repl("> ");

        repl.Add("join", HandleJoin);
        repl.Add("exit", HandleExit);

        await repl.RunAsync();
    }

    static async Task HandleJoin(ReplContext ctx) {
        if (ctx.Args.Count != 3) {
            await ctx.WriteLineAsync("Usage: join <ip> <port> <nodeId>");
            return;
        }

        string ip = ctx.Args[0];

        if (!ushort.TryParse(ctx.Args[1], out ushort _port)) {
            await ctx.WriteLineAsync("Le port doit être valide.");
            return;
        }
        int port = _port;

        string nodeId = ctx.Args[2];
        await ctx.WriteLineAsync($"On veut join {ip} {port} {nodeId}");
    }

    static Task HandleExit(ReplContext ctx) {
        ctx.Exit();
        return Task.CompletedTask;
    }
}
