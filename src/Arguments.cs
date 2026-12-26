namespace PngCli;

/// <summary>A command's arguments, checked against the options it takes.</summary>
class Arguments
{
    readonly List<(string Option, string Value)> options = [];

    readonly HashSet<string> given = [];

    public List<string> Positional { get; } = [];

    /// <param name="withValue">The options it takes, separated by spaces. Each has a value.</param>
    /// <param name="repeatable">Those that can be given more than once.</param>
    /// <param name="output">Which positional is the output path, counted from 0. It can be given as --out instead.</param>
    /// <param name="more">Whether it takes more positional arguments than that. An output at the end stays the last one.</param>
    /// <param name="flags">Options without a value.</param>
    public Arguments(string command, string[] args, int positionals, string withValue = "", string repeatable = "", int? output = null, bool more = false, string flags = "")
    {
        var usage = $"\nUsage: {Help.Find(command)!.Usage}\nRun \"pngcli {command} --help\" for details.";
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal)) { Positional.Add(args[i]); continue; }
            var option = args[i];
            if (flags.Split(' ').Contains(option[2..]) && option != "--") { given.Add(option[2..]); continue; }
            if (option == "--" || !$"{withValue} {repeatable}{(output != null ? " out" : "")}".Split(' ').Contains(option[2..])) throw new CliError($"unknown option {option}{usage}");
            if (++i == args.Length) throw new CliError($"{option} needs a value{usage}");
            if (Get(option[2..]) != null && !repeatable.Split(' ').Contains(option[2..])) throw new CliError($"{option} was given more than once");
            options.Add((option[2..], args[i]));
        }
        if (output is { } index && Get("out") is { } path)
        {
            if (Positional.Count == positionals && !more) throw new CliError($"the output path was given twice, as {Positional[index]} and as --out {path}; give it once{usage}");
            if (Positional.Count < positionals - 1 || (Positional.Count > positionals && !more)) throw new CliError($"expected {positionals - 1} argument(s) next to --out, got {Positional.Count}{usage}");
            Positional.Insert(more && index == positionals - 1 ? Positional.Count : index, path);
        }
        if (Positional.Count < positionals || (Positional.Count > positionals && !more)) throw new CliError($"expected {positionals}{(more ? " or more" : "")} argument(s), got {Positional.Count}{usage}");
    }

    public bool Has(string flag) => given.Contains(flag);

    public string? Get(string option) => All(option).FirstOrDefault();

    /// <summary>The values of a repeatable option, in order.</summary>
    public IEnumerable<string> All(string option) => options.Where(o => o.Option == option).Select(o => o.Value);
}
