using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using Glyphotype.GlyphAnalysisDTOs;
using Glyphotype.Interfaces;

namespace ConsoleUtility;

/// <summary>
/// <c>lowerstay dir lines.tsv</c>: reads the corpus and the lines once and stays, to lower them again in seconds each time the lowering
/// rules are built anew. A request is a file <c>dir/ask.txt</c> with two lines, the folder of the new build and the folder to write to; the
/// answer is <c>dir/answer.txt</c>, whose last line is "done" or starts with "failed". <c>dir/stop.txt</c> ends it.
/// <para>
/// Only the rules (MTGRulesIR and this program) are taken from the new build. A build with another parser or grammar would read the
/// cards differently, so it is refused, and this must be started again.
/// </para>
/// </summary>
static class LowerStay
{
    static readonly string[] _kept = ["Glyphotype.dll", "MTGGlyphs.dll", "MTGRulesModel.dll"];

    public static void Run(IDocumentRepository repository, string dir, string linesPath)
    {
        Directory.CreateDirectory(dir);
        string ask = Path.Combine(dir, "ask.txt"), answer = Path.Combine(dir, "answer.txt"), stop = Path.Combine(dir, "stop.txt"), ready = Path.Combine(dir, "ready.txt");
        foreach (var old in new[] { ask, answer, stop, ready })
            File.Delete(old);
        var documents = Lower.Read(repository, 1);
        var lines = Lower.ReadLines(linesPath);
        File.WriteAllText(ready, $"{Environment.ProcessId}");
        while (!File.Exists(stop))
        {
            if (!File.Exists(ask))
            {
                Thread.Sleep(200);
                continue;
            }
            var asked = File.ReadAllLines(ask);
            File.Delete(ask);
            var console = Console.Out;
            using var said = new StringWriter();
            try
            {
                Console.SetOut(said);
                Again(asked[0], asked[1], documents, lines);
                said.WriteLine("done");
            }
            catch (Exception e)
            {
                said.WriteLine("failed: " + (e.InnerException ?? e).ToString().ReplaceLineEndings(" "));
            }
            finally
            {
                Console.SetOut(console);
            }
            File.WriteAllText(answer + ".part", said.ToString());
            File.Move(answer + ".part", answer, true);
        }
        File.Delete(ready);
    }

    static void Again(string build, string outDir, object documents, object lines)
    {
        foreach (var name in _kept)
            if (Hash(Path.Combine(build, name)) != Hash(Path.Combine(AppContext.BaseDirectory, name)))
                throw new InvalidOperationException($"{name} is not the one the cards were read with: start lowerstay again");
        var context = new Rules(build);
        try
        {
            var lower = context.LoadFromBytes("ConsoleUtility.dll").GetType("ConsoleUtility.Lower", true);
            var overrides = context.LoadFromBytes("MTGRulesIR.dll").GetType("MTGRulesIR.Lowering.LineOverrides", true).GetMethod("Load", [typeof(string)]).Invoke(null, [Path.Combine(build, "Overrides")]);
            Directory.CreateDirectory(outDir);
            lower.GetMethod("Write").Invoke(null, [documents, overrides, outDir]);
            lower.GetMethod("WriteLines").Invoke(null, [lines, Path.Combine(outDir, "lines.jsonl")]);
        }
        finally
        {
            context.Unload();
        }
    }

    static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    /// <summary>The new build's rules, read from bytes so that the build can be written again; everything else is what is loaded already.</summary>
    sealed class Rules(string build) : AssemblyLoadContext(isCollectible: true)
    {
        readonly Dictionary<string, Assembly> _loaded = [];

        public Assembly LoadFromBytes(string file)
        {
            if (!_loaded.TryGetValue(file, out var assembly))
                _loaded[file] = assembly = LoadFromStream(new MemoryStream(File.ReadAllBytes(Path.Combine(build, file))));
            return assembly;
        }

        protected override Assembly Load(AssemblyName name) => name.Name == "MTGRulesIR" ? LoadFromBytes("MTGRulesIR.dll") : null;
    }
}
