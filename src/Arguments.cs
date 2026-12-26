namespace PngCli;

/// <summary>A command's arguments, checked against the options it takes.</summary>
class Arguments
{
    readonly List<(string Option, string Value)> options = [];

    public List<string> Positional { get; } = [];

    /// <param name="withValue">The options it takes, separated by spaces. Each has a value.</param>
    /// <param name="repeatable">Those that can be given more than once.</param>
    public Arguments(string command, string[] args, int positionals, string withValue = "", string repeatable = "")
    {
        var usage = $"\nUsage: {Help.Find(command)!.Usage}\nRun \"pngcli {command} --help\" for details.";
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal)) { Positional.Add(args[i]); continue; }
            var option = args[i];
            if (option == "--" || !$"{withValue} {repeatable}".Split(' ').Contains(option[2..])) throw new CliError($"unknown option {option}{usage}");
            if (++i == args.Length) throw new CliError($"{option} needs a value{usage}");
            if (Get(option[2..]) != null && !repeatable.Split(' ').Contains(option[2..])) throw new CliError($"{option} was given more than once");
            options.Add((option[2..], args[i]));
        }
        if (Positional.Count != positionals) throw new CliError($"expected {positionals} argument(s), got {Positional.Count}{usage}");
    }

    public string? Get(string option) => All(option).FirstOrDefault();

    /// <summary>The values of a repeatable option, in order.</summary>
    public IEnumerable<string> All(string option) => options.Where(o => o.Option == option).Select(o => o.Value);
}
