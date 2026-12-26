namespace PngCli;

/// <summary>A command's arguments, checked against the options it takes.</summary>
class Arguments
{
    readonly Dictionary<string, string> options = [];

    public List<string> Positional { get; } = [];

    /// <param name="withValue">The options it takes, separated by spaces. Each has a value.</param>
    public Arguments(string command, string[] args, int positionals, string withValue = "")
    {
        var usage = $"\nUsage: {Help.Find(command)!.Usage}\nRun \"pngcli {command} --help\" for details.";
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal)) { Positional.Add(args[i]); continue; }
            var option = args[i];
            if (option == "--" || !withValue.Split(' ').Contains(option[2..])) throw new CliError($"unknown option {option}{usage}");
            if (++i == args.Length) throw new CliError($"{option} needs a value{usage}");
            if (!options.TryAdd(option[2..], args[i])) throw new CliError($"{option} was given more than once");
        }
        if (Positional.Count != positionals) throw new CliError($"expected {positionals} argument(s), got {Positional.Count}{usage}");
    }

    public string? Get(string option) => options.GetValueOrDefault(option);
}
