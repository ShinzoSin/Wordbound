using System;
using System.Collections.Generic;
using System.IO;

namespace Wordbound
{
    [Serializable]
    public sealed class Progress
    {
        public string starter;
        public List<string> learned = new List<string>();
        public int wood;
        public int ore;
        public int quest;
        public bool chair;
    }

    public sealed class WordBank
    {
        private readonly Dictionary<string, string> groups = new Dictionary<string, string>();

        public WordBank(string text)
        {
            using (var reader = new StringReader(text))
            {
                string line;
                string group = "";
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line == "NOUNS" || line == "VERBS")
                        continue;
                    if (char.IsUpper(line[0]))
                        group = line;
                    else
                        groups.Add(line, group);
                }
            }
        }

        public bool Contains(string word) => groups.ContainsKey(word);
        public string Group(string word) => groups[word];
        public static string Display(string word) => char.ToUpperInvariant(word[0]) + word.Substring(1);
    }

    public sealed class Cast
    {
        public const double InitialSeconds = 8;
        public readonly List<string> Words = new List<string>();
        private double deadline;

        public Cast(string starter, double now)
        {
            Words.Add(starter);
            deadline = now + InitialSeconds;
        }

        public double Remaining(double now) => Math.Max(0, deadline - now);

        public bool Append(string word, double now)
        {
            double remaining = Remaining(now);
            if (remaining == 0 || Words.Contains(word))
                return false;

            Words.Add(word);
            deadline = now + remaining / 2;
            return true;
        }

        public bool Ready
        {
            get
            {
                foreach (string word in Words)
                {
                    switch (word)
                    {
                        case "cube":
                        case "bounce":
                        case "throw":
                        case "fire":
                        case "iron":
                            break;
                        default:
                            return false;
                    }
                }
                return !(Words.Contains("fire") && Words.Contains("iron"));
            }
        }

        public string Preview
        {
            get
            {
                if (!Ready)
                    return "Incomplete combination";
                string material = Words.Contains("fire") ? "fire" : Words.Contains("iron") ? "iron" : "arcane";
                string shape = Words.Contains("cube") ? "cube" : "orb";
                string delivery = Words.Contains("bounce") ? "ricocheting" : "straight";
                return $"{delivery} {material} {shape}";
            }
        }
    }
}
