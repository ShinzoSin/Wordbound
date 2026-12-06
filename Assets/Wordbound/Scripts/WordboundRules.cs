using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;

namespace Wordbound
{
    [Serializable]
    public sealed class Progress
    {
        public string starter;
        public List<string> learned = new List<string>();
        public List<string> disabledWords = new List<string>();
        public int wood;
        public int ore;
        public int quest;
        public bool chair;
    }

    public sealed class WordBank
    {
        private readonly Dictionary<string, string> groups = new Dictionary<string, string>();
        private readonly HashSet<string> nouns = new HashSet<string>();

        public WordBank(string text, string interactions)
        {
            using (var reader = new StringReader(text))
            {
                string line;
                string group = "";
                bool readingNouns = false;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0)
                        continue;
                    if (line == "NOUNS" || line == "VERBS")
                    {
                        readingNouns = line == "NOUNS";
                        continue;
                    }
                    if (char.IsUpper(line[0]))
                        group = line;
                    else
                    {
                        groups.Add(line, group);
                        if (readingNouns)
                            nouns.Add(line);
                    }
                }
            }
            LoadInteractions(interactions);
        }

        public readonly Dictionary<string, Interaction> Interactions = new Dictionary<string, Interaction>();
        public string[] Words => groups.Keys.ToArray();

        public sealed class Interaction
        {
            public string Word;
            public string Site;
            public string Theme;
            public ActionKind Action;
            public float Strength;
        }

        public enum ActionKind
        {
            Form, Swarm, Push, Crush, Grab, Dash, Leap, Warn, Pierce, Bind, Trap, Lift, Slash, Guard,
            Chase, Echo, Dive, Lure, Sense, Mark, Slow, Shock, Split, Shatter, Deflect, Dry, Erode,
            Cleanse, Stun, Corrode, Smother, Hide, Ignite, Burn, Chill, Freeze, Melt, Vaporise, Scald,
            Soak, Stack, Harden, Mend, Bloom, Repel, Unfold, Glide, Heal, Soften, Grow, Sting, Weave,
            Plant, Drag, Bend, Hover, Condense, Drift, Darken, Drop, Slide, Rise, Pull, Shoot, Signal,
            Build, Spin, Illuminate, Reflect, Block, Launch, Roll, Bounce, Fall, Fly, Follow, Orbit,
            Return, Swing, Teleport, Throw, Crack, Snap, Squeeze, Strike, Boil, Char, Dissolve, Flood,
            Quench, Rust, Scorch, Spark, Carve, Craft, Duplicate, Expand, Fold, Forge, Join, Merge,
            Mould, Polish, Shape, Shrink, Sprout, Stitch, Distract, Feed, Reveal, Silence, Summon, Track
        }

        private void LoadInteractions(string text)
        {
            using (var reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                        continue;
                    string[] fields = line.Split('|');
                    if (fields.Length != 5 || !Contains(fields[0]))
                        throw new FormatException($"Invalid Wordbound interaction row: {line}");
                    Interactions.Add(fields[0], new Interaction
                    {
                        Word = fields[0],
                        Site = fields[1],
                        Theme = fields[2],
                        Action = (ActionKind)Enum.Parse(typeof(ActionKind), fields[3], true),
                        Strength = float.Parse(fields[4], CultureInfo.InvariantCulture)
                    });
                }
            }
            var missing = groups.Keys.Where(word => !Interactions.ContainsKey(word)).ToArray();
            if (missing.Length > 0)
                throw new FormatException("Missing interactions for " + string.Join(", ", missing));
        }

        public bool IsNoun(string word) => nouns.Contains(word);
        public bool Contains(string word) => groups.ContainsKey(word);
        public string Group(string word) => groups[word];
        public static string Display(string word) => char.ToUpperInvariant(word[0]) + word.Substring(1);

        public bool MatchesMainWord(string mainWord, string word) =>
            SpellRole(mainWord) == SpellRole(word);

        private string SpellRole(string word)
        {
            if (word == "summon" || word == "shape" || word == "duplicate")
                return word;
            string group = Group(word);
            return IsNoun(word) || group == "Motion and delivery" ? group : "Effects";
        }

        public string[] ResolveSpell(string mainWord, IReadOnlyList<string> words)
        {
            string role = SpellRole(mainWord);
            string replacement = mainWord;
            int slot = -1;
            var result = new List<string>();
            for (int i = 0; i < words.Count; i++)
            {
                string word = words[i];
                if (word == Cast.OverrideWord)
                {
                    if (i + 1 < words.Count && MatchesMainWord(mainWord, words[i + 1]))
                    {
                        replacement = words[++i];
                        if (slot < 0)
                            slot = result.Count;
                    }
                    continue;
                }

                if (i + 1 < words.Count && ((role == "Animals" && word == "summon") ||
                    (role == "Shapes" && word == "shape")) && MatchesMainWord(mainWord, words[i + 1]))
                {
                    if (word == "summon")
                        result.Add(word);
                    replacement = words[++i];
                    if (slot < 0)
                        slot = result.Count;
                }
                else if (MatchesMainWord(mainWord, word))
                {
                    if (slot < 0)
                        slot = result.Count;
                }
                else
                    result.Add(word);
            }

            if (slot >= 0)
                result.Insert(slot, replacement);
            else if ((role == "Animals" && result.Contains("summon")) ||
                (role == "Shapes" && result.Any(word => Group(word) == "Elements and materials") &&
                 !result.Contains("summon") && !result.Contains("lightning") &&
                 !result.Any(word => IsNoun(word) && Group(word) != "Elements and materials")))
                result.Add(mainWord);

            return result.ToArray();
        }
    }

    public sealed class Cast
    {
        public const double InitialSeconds = 30;
        public const string OverrideWord = "override";
        public readonly List<string> Words = new List<string>();
        private double deadline;

        public Cast(double now)
        {
            deadline = now + InitialSeconds;
        }

        public double Remaining(double now) => Math.Max(0, deadline - now);

        public bool Append(string word, double now)
        {
            double remaining = Remaining(now);
            if (remaining == 0 || Words.Contains(word))
                return false;

            Words.Add(word);
            if (Words.Count > 1)
                deadline = now + remaining / 2;
            return true;
        }

        public bool CanConfirm => Words.Count > 0 && Words[Words.Count - 1] != OverrideWord;
        public string Preview => string.Join(" + ", Words.Select(WordBank.Display));
    }
}
