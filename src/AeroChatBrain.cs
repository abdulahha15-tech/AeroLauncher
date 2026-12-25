using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BlueLauncher
{
    /// <summary>
    /// Локальный «мозг» Аэро для чата лаунчера: тот же мини-ИИ, что у Telegram-бота
    /// (наивный Байес по intents.tsv), плюс ответы по ключевым словам. Работает офлайн.
    /// </summary>
    internal static class AeroChatBrain
    {
        private static MiniAi _ai;
        private static bool _loaded;
        private static readonly object _lock = new object();
        private static readonly Random _rnd = new Random();

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                string path = Path.Combine(AppPaths.AssetsDirectory, "UI", "intents.tsv");
                if (!File.Exists(path)) return;
                List<KeyValuePair<string, string>> samples = new List<KeyValuePair<string, string>>();
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string line = raw.TrimStart('\uFEFF');
                    if (line.StartsWith("#")) continue;
                    int tab = line.IndexOf('\t');
                    if (tab <= 0) continue;
                    string intent = line.Substring(0, tab).Trim();
                    string phrase = line.Substring(tab + 1).Trim();
                    if (intent.Length > 0 && phrase.Length > 0) samples.Add(new KeyValuePair<string, string>(intent, phrase));
                }
                if (samples.Count == 0) return;
                MiniAi ai = new MiniAi();
                ai.Train(samples);
                _ai = ai;
            }
            catch { }
        }

        /// <summary>Похоже ли сообщение на запрос сборки мод-пака: «собери сборку», «сделай мод-пак» и т.п.</summary>
        public static bool IsModpackRequest(string text)
        {
            string u = (text ?? "").ToLowerInvariant().Replace("ё", "е");
            if (u.Length == 0) return false;
            if (u.IndexOf("модпак", StringComparison.Ordinal) >= 0 || u.IndexOf("мод-пак", StringComparison.Ordinal) >= 0) return true;
            bool action = ContainsAny(u, "собер", "сделай", "построй", "создай", "подготовь", "соберу", "создам", "настрой", "собрать", "поставь");
            bool pack = ContainsAny(u, "сборк", "модпак", "мод-пак", "пак мод", "набор мод", "подборк");
            if (action && pack) return true;
            if (ContainsAny(u, "собери мне") && ContainsAny(u, "мод")) return true;
            return false;
        }

        /// <summary>Обращение имени Аэро: отрезает «Аэро, …» и возвращает текст без него.</summary>
        public static string StripAddress(string text)
        {
            string t = (text ?? "").Trim();
            string rest;
            if (TryStripNameAddress(t, out rest)) return string.IsNullOrWhiteSpace(rest) ? "" : rest.Trim();
            return t;
        }

        /// <summary>Приветствие перед началом сборки. topics — уже определённые темы (может быть пустым).</summary>
        public static string ModpackIntro(List<string> topics)
        {
            string t = topics != null && topics.Count > 0 ? AeroModpackService.TopicNamesText(topics) : "";
            if (t.Length > 0)
                return "Принято! Сейчас соберу мод-пак на тему «" + t + "»: поищу моды на Modrinth, подходящие к твоей версии, и скачаю. Секунду…";
            return "Принято! Сейчас соберу мод-пак: поищу подходящие моды на Modrinth и скачаю их к твоей версии. Секунду…";
        }

        /// <summary>Итог сборки: список установленных модов или причина неудачи.</summary>
        public static string ModpackReport(List<string> topics, List<string> titles, string error, string buildName)
        {
            bool horror = topics != null && topics.Contains("horror");
            if (titles == null || titles.Count == 0)
                return "Не получилось собрать мод-пак: " + (string.IsNullOrEmpty(error) ? "ничего не нашлось" : error) + ". Попробуй уточнить тему или версию (например, «собери хоррор-сборку»).";
            StringBuilder sb = new StringBuilder();
            if (horror)
                sb.Append("Оох. Хоррор-моды — это страшно… Но если ты этого хочешь, то я собрал мод-пак с модами: ");
            else
                sb.Append("Готово! Собрал мод-пак с модами: ");
            sb.Append(string.Join(", ", titles)).Append(".");
            if (!string.IsNullOrEmpty(buildName)) sb.Append(" Сборка «" + buildName + "» появилась во вкладке «Сборки».");
            sb.Append(" Удачной игры!");
            return sb.ToString();
        }

        /// <summary>Ответ Аэро на сообщение игрока. nick — ник для подстановки %n.</summary>
        public static string Ask(string text, string nick)
        {
            lock (_lock)
            {
                EnsureLoaded();
                string t = (text ?? "").Trim();
                string rest;
                if (TryStripNameAddress(t, out rest)) t = string.IsNullOrWhiteSpace(rest) ? "привет" : rest;
                string answer = LocalAnswer(t);
                return ApplyNick(answer, nick);
            }
        }

        private static string ApplyNick(string text, string nick)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string n = string.IsNullOrEmpty(nick) ? "друг" : nick;
            return text.Replace("%n", n).Replace("%name", n);
        }

        /// <summary>Отрезает обращение «Аэро, …» в начале сообщения (регистр и «е/э» не важны).</summary>
        private static bool TryStripNameAddress(string text, out string rest)
        {
            rest = text ?? "";
            string s = (text ?? "").TrimStart();
            if (s.Length == 0) return false;
            string low = s.ToLowerInvariant();
            string[] names = new string[] { "аэро", "аеро", "aero" };
            foreach (string name in names)
            {
                if (!low.StartsWith(name)) continue;
                if (s.Length == name.Length) { rest = ""; return true; }
                char c = s[name.Length];
                if (char.IsLetterOrDigit(c)) continue;
                rest = s.Substring(name.Length).TrimStart(' ', ',', ':', ';', '!', '?', '.', '-', '—', '(', ')', '…', '\t');
                return true;
            }
            return false;
        }

        private static string LocalAnswer(string text)
        {
            if (_ai != null)
            {
                // Насколько вопрос «про наш лаунчер»: доля слов, которые классификатор видел в обучении.
                string norm = MiniAi.Normalize(text);
                string[] words = norm.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                int known = 0, counted = 0;
                foreach (string w in words)
                {
                    if (w.Length < 3) continue;
                    counted++;
                    if (_ai.ContainsWord(w)) known++;
                }
                double coverage = counted == 0 ? 0 : (double)known / counted;
                double conf, margin;
                string intent = _ai.Predict(text, out conf, out margin);
                if (intent != null && coverage >= 0.6 && conf >= 0.45 && margin >= 1.5)
                {
                    string ans = AnswerFor(intent);
                    if (!string.IsNullOrEmpty(ans)) return ans;
                }
            }
            return KeywordAnswer(text);
        }

        private static string AnswerFor(string intent)
        {
            switch (intent)
            {
                case "greeting":
                    return Pick("Замечательно! А как ты, %n?", "Привет, %n! Я Аэро, самый стеклянный куб в округе. Как сам?", "Привет, %n! Всё прозрачно и отлично. Чем могу помочь?", "Здравствуй, %n! Рад тебя видеть. Что подсказать?");
                case "how_are_you":
                    return Pick("Замечательно! А как ты, %n?", "Всё отлично — стекло сияет. А как ты, %n?", "У меня всё хорошо, я же стеклянный и лёгкий. Как ты, %n?", "Прекрасно! Стекло блестит, куб доволен. А у тебя как, %n?");
                case "thanks":
                    return Pick("Всегда пожалуйста, %n!", "Не за что, %n! Обращайся.", "Пожалуйста, %n! Рад помочь.");
                case "bye":
                    return Pick("Пока, %n! Возвращайся, если что-то понадобится.", "До встречи, %n! Я всегда тут, на связи.");
                case "who_are_you":
                    return "Я Аэро — стеклянный куб с лицом, очень похож на серного куба из Minecraft, только целиком из стекла: прозрачный, голубоватый, с двумя глазами и улыбкой. Живу в AeroLauncher и помогаю игрокам.";
                case "help":
                    return HelpText();
                case "about_launcher":
                    return "AeroLauncher — лаунчер Minecraft в стиле Frutiger Aero: светлый, стеклянный, с облаками и анимациями. Внутри — версии, моды (Modrinth), скины, сборки, аккаунты, чат и новости от разработчика.";
                case "versions":
                    return "Версии — вкладка «Версии»: там каталог версий Minecraft с фильтрами «все / релизы / Fabric». Выбранную версию можно скачать и запустить, а на Главной есть быстрый выбор.";
                case "mods":
                    return "Моды — вкладка «Моды»: каталог Modrinth и установленные моды. Найди мод и установи его к версии; некоторые моды работают только с Fabric.";
                case "skins":
                    return "Скины — вкладка «Скины»: можно загрузить PNG-скин или найти по нику. Аватарка в чате и профиле берётся из твоего скина.";
                case "builds":
                    return "Сборки — вкладка «Сборки»: там создаются профили под версию — наборы модов и настроек.";
                case "accounts":
                    return "Аккаунты — вход по лицензии или игра без входа. Открыть можно на Главной по карточке аккаунта.";
                case "chat":
                    return "Чат — во вкладке «Чат». Переписки открываются по взаимному согласию; есть «Избранное» для личных заметок. Можно отправлять фото, видео и файлы до 100 МБ — их можно скачать и открыть.";
                case "news":
                    return "Новости — вкладка «Новости»: туда разработчик публикует новости и анонсы обновлений.";
                case "settings":
                    return "Настройки — вкладка «Настройки»: папка игры, Java, ОЗУ и JVM-аргументы.";
                case "update":
                    return "Лаунчер сам проверяет обновления и предлагает их установить — следи за подсказкой при запуске.";
                case "ctrl_k":
                    return "Ctrl+K открывает быструю палитру команд: версии, вкладки, аккаунты.";
                case "admin":
                    return "AeroAdmin — админ-панель для публикации новостей и обновлений лаунчера.";
                case "performance":
                    return "Если игра тормозит, попробуй 4096 МБ ОЗУ в Настройках и полноэкранный режим.";
                case "launch_problem":
                    return "Если игра не запускается: проверь, что версия установлена, укажи в Настройках Java и ОЗУ (например, 4096 МБ). Если ошибка осталась — напиши её текст разработчику.";
                case "compliment":
                    return Pick("Спасибо! Я стараюсь быть полезным.", "Приятно! Стеклянные щёки даже порозовели.", "Спасибо! Рад, что смог помочь.");
                case "get_launcher":
                    return "Ссылку на скачивание лаунчера обычно даёт разработчик; после запуска AeroLauncher сам проверяет обновления и предложит установить новую версию.";
            }
            return null;
        }

        private static string Pick(params string[] variants)
        {
            return variants[_rnd.Next(variants.Length)];
        }

        private static bool ContainsAny(string s, params string[] keys)
        {
            foreach (string k in keys) if (s.IndexOf(k, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private static string HelpText()
        {
            return "Я Аэро — стеклянный куб и маскот AeroLauncher. Подскажу:\n" +
                "• Версии — как скачать и запустить игру;\n" +
                "• Моды — каталог Modrinth и установка модов;\n" +
                "• Скины — загрузка PNG или поиск по нику;\n" +
                "• Сборки — профили под версию;\n" +
                "• Аккаунты — вход по лицензии;\n" +
                "• Чат — переписки, «Избранное» и вложения;\n" +
                "• Новости и Настройки.\n" +
                "Просто напиши вопрос обычным текстом.";
        }

        private static string KeywordAnswer(string text)
        {
            string u = (text ?? "").ToLowerInvariant().Replace("ё", "е").Trim();
            if (u.Length == 0) return null;

            if (ContainsAny(u, "как дела", "как ты", "как настроение", "как жизнь", "как поживаешь", "как сам"))
                return Pick("Замечательно! А как ты, %n?", "Всё отлично — стекло сияет. А как ты, %n?", "У меня всё хорошо! А у тебя как, %n?");
            if (ContainsAny(u, "привет", "здравств", "хай", "добрый день", "доброе утро", "добрый вечер", "hello", "hi"))
                return Pick("Замечательно! А как ты, %n?", "Привет, %n! Я Аэро, самый стеклянный куб в округе. Как сам?", "Привет, %n! Всё прозрачно и отлично. Чем могу помочь?", "Здравствуй, %n! Рад тебя видеть. Что подсказать?");
            if (ContainsAny(u, "спасибо", "благодар", "спс"))
                return Pick("Всегда пожалуйста!", "Не за что! Обращайся.", "Пожалуйста! Рад помочь.");
            if (ContainsAny(u, "пока", "до свидания", "досвид", "bye"))
                return "Пока! Возвращайся, если что-то понадобится.";
            if (ContainsAny(u, "кто ты", "что ты такое", "что ты за", "твое имя", "как тебя зовут"))
                return "Я Аэро — стеклянный куб с лицом, очень похож на серного куба из Minecraft, только целиком из стекла: прозрачный, голубоватый, с двумя глазами и улыбкой. Живу в AeroLauncher и помогаю игрокам.";
            if (ContainsAny(u, "помощь", "что умеешь", "хелп", "help", "команды"))
                return HelpText();
            if (ContainsAny(u, "что такое aerolauncher", "что такое аеролаунчер", "о лаунчере", "про лаунчер", "расскажи о лаунчере"))
                return "AeroLauncher — лаунчер Minecraft в стиле Frutiger Aero: светлый, стеклянный, с облаками и анимациями. Внутри — версии, моды (Modrinth), скины, сборки, аккаунты, чат и новости от разработчика.";
            if (ContainsAny(u, "верси", "fabric", "релиз"))
                return "Версии — вкладка «Версии»: там каталог версий Minecraft с фильтрами «все / релизы / Fabric». Выбранную версию можно скачать и запустить, а на Главной есть быстрый выбор.";
            if (ContainsAny(u, "мод"))
                return "Моды — вкладка «Моды»: каталог Modrinth и установленные моды. Найди мод и установи его к версии; некоторые моды работают только с Fabric.";
            if (ContainsAny(u, "скин"))
                return "Скины — вкладка «Скины»: можно загрузить PNG-скин или найти по нику. Аватарка в чате и профиле берётся из твоего скина.";
            if (ContainsAny(u, "сборк"))
                return "Сборки — вкладка «Сборки»: там создаются профили под версию — наборы модов и настроек.";
            if (ContainsAny(u, "аккаунт", "лицензи", "войти", "вход"))
                return "Аккаунты — вход по лицензии или игра без входа. Открыть можно на Главной по карточке аккаунта.";
            if (ContainsAny(u, "чат", "сообщени", "избранн", "вложени", "файл", "фото", "видео"))
                return "Чат — во вкладке «Чат». Переписки открываются по взаимному согласию; есть «Избранное» для личных заметок. Можно отправлять фото, видео и файлы до 100 МБ — их можно скачать и открыть.";
            if (ContainsAny(u, "новост"))
                return "Новости — вкладка «Новости»: туда разработчик публикует новости и анонсы обновлений.";
            if (ContainsAny(u, "настройк", "озу", "java", "javа", "память", "jvm", "папка игры"))
                return "Настройки — вкладка «Настройки»: папка игры, Java, ОЗУ и JVM-аргументы.";
            if (ContainsAny(u, "обнов", "апдейт", "update"))
                return "Лаунчер сам проверяет обновления и предлагает их установить — следи за подсказкой при запуске.";
            if (ContainsAny(u, "ctrl+k", "ctrl k", "палитр", "быстр"))
                return "Ctrl+K открывает быструю палитру команд: версии, вкладки, аккаунты.";
            if (ContainsAny(u, "админ", "aeroadmin"))
                return "AeroAdmin — админ-панель для публикации новостей и обновлений лаунчера.";
            if (ContainsAny(u, "тормоз", "лагает", "лаги", "fps"))
                return "Если игра тормозит, попробуй 4096 МБ ОЗУ в Настройках и полноэкранный режим.";
            if (ContainsAny(u, "не запускается", "не работает", "ошибк", "вылет", "запуск", "играть"))
                return "Если игра не запускается: проверь, что версия установлена, укажи в Настройках Java и ОЗУ (например, 4096 МБ). Если ошибка осталась — напиши её текст разработчику.";
            return "Хм, мои стеклянные мозги тут пасуют… Спроси меня про AeroLauncher: версии, моды, скины, сборки, аккаунты, чат, новости, настройки.";
        }
    }
}
