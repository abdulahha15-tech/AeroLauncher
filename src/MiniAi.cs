using System;
using System.Collections.Generic;
using System.Text;

namespace BlueLauncher
{
    /// <summary>
    /// Мини-ИИ без внешних API: наивный байесовский классификатор намерений.
    /// Идея та же, что MultinomialNB + CountVectorizer из scikit-learn:
    /// текст → мешок слов и символьных n-грамм → вероятности классов по формуле Байеса.
    /// Обучается при старте на файле intents.tsv.
    /// </summary>
    internal sealed class MiniAi
    {
        private readonly Dictionary<string, int> _classIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _classes = new List<string>();
        private readonly List<Dictionary<string, double>> _counts = new List<Dictionary<string, double>>();
        private readonly List<double> _totals = new List<double>();
        private readonly List<double> _docCounts = new List<double>();
        private readonly HashSet<string> _vocab = new HashSet<string>(StringComparer.Ordinal);
        private readonly double _alpha = 1.0;

        public int ClassCount { get { return _classes.Count; } }
        public int FeatureCount { get { return _vocab.Count; } }

        /// <summary>Известно ли классификатору такое слово (для оценки «понял ли я вопрос»).</summary>
        public bool ContainsWord(string word)
        {
            return !string.IsNullOrEmpty(word) && _vocab.Contains("w:" + word);
        }

        /// <summary>Нижний регистр, ё→е, только буквы/цифры, пробелы между словами.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = text.ToLowerInvariant().Replace("ё", "е");
            StringBuilder sb = new StringBuilder(s.Length);
            bool space = true;
            foreach (char ch in s)
            {
                if (char.IsLetterOrDigit(ch)) { sb.Append(ch); space = false; }
                else if (!space) { sb.Append(' '); space = true; }
            }
            return sb.ToString().Trim();
        }

        /// <summary>Признаки текста: слова целиком (вес 2) + символьные 3- и 4-граммы (устойчиво к окончаниям и опечаткам).</summary>
        public static List<string> Features(string text)
        {
            List<string> feats = new List<string>();
            string u = Normalize(text);
            if (u.Length == 0) return feats;
            string[] words = u.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string w in words)
            {
                if (w.Length == 0) continue;
                feats.Add("w:" + w);
                feats.Add("w:" + w);
                if (w.Length >= 4)
                {
                    for (int i = 0; i + 3 <= w.Length; i++) feats.Add("c:" + w.Substring(i, 3));
                    if (w.Length >= 5)
                    {
                        for (int i = 0; i + 4 <= w.Length; i++) feats.Add("c:" + w.Substring(i, 4));
                    }
                }
            }
            return feats;
        }

        public void Train(IEnumerable<KeyValuePair<string, string>> samples)
        {
            _classIndex.Clear();
            _classes.Clear();
            _counts.Clear();
            _totals.Clear();
            _docCounts.Clear();
            _vocab.Clear();
            foreach (KeyValuePair<string, string> kv in samples)
            {
                int ci = GetOrAddClass(kv.Key);
                _docCounts[ci] += 1;
                List<string> feats = Features(kv.Value);
                foreach (string f in feats)
                {
                    double c;
                    if (!_counts[ci].TryGetValue(f, out c)) c = 0;
                    _counts[ci][f] = c + 1;
                    _totals[ci] += 1;
                    _vocab.Add(f);
                }
            }
        }

        private int GetOrAddClass(string cls)
        {
            int ci;
            if (_classIndex.TryGetValue(cls, out ci)) return ci;
            ci = _classes.Count;
            _classIndex[cls] = ci;
            _classes.Add(cls);
            _counts.Add(new Dictionary<string, double>(StringComparer.Ordinal));
            _totals.Add(0);
            _docCounts.Add(0);
            return ci;
        }

        /// <summary>Лучший класс, вероятность (softmax по лог-оценкам NB) и отрыв от второго места.</summary>
        public string Predict(string text, out double confidence, out double margin)
        {
            confidence = 0;
            margin = 0;
            if (_classes.Count == 0) return null;
            List<string> feats = Features(text);
            if (feats.Count == 0) return null;
            int n = _classes.Count;
            double v = Math.Max(_vocab.Count, 1);
            double totalDocs = 0;
            foreach (double d in _docCounts) totalDocs += d;

            double[] scores = new double[n];
            int useful = 0;
            for (int ci = 0; ci < n; ci++)
            {
                double sc = Math.Log((_docCounts[ci] + 0.5) / (totalDocs + 0.5 * n));
                Dictionary<string, double> cc = _counts[ci];
                double denom = _totals[ci] + _alpha * v;
                foreach (string f in feats)
                {
                    if (!_vocab.Contains(f)) continue;
                    double cnt;
                    if (!cc.TryGetValue(f, out cnt)) cnt = 0;
                    sc += Math.Log((cnt + _alpha) / denom);
                    useful++;
                }
                scores[ci] = sc;
            }
            if (useful == 0) return null;

            int best = 0;
            for (int i = 1; i < n; i++) if (scores[i] > scores[best]) best = i;
            double max = scores[best];
            double sum = 0;
            for (int i = 0; i < n; i++) sum += Math.Exp(scores[i] - max);
            confidence = 1.0 / sum;

            int second = -1;
            for (int i = 0; i < n; i++)
            {
                if (i == best) continue;
                if (second < 0 || scores[i] > scores[second]) second = i;
            }
            margin = second >= 0 ? max - scores[second] : 99;
            return _classes[best];
        }
    }
}
