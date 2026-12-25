using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlueLauncher
{
    public class ChatMessage
    {
        public string Id { get; set; }
        public string From { get; set; }
        public string Text { get; set; }
        public long Ts { get; set; }
        public bool Mine { get; set; }
        // Вложение: файл, фото или видео. Хранится на внешнем хостинге, в переписку сохраняется только ссылка.
        public string AttachmentUrl { get; set; }
        public string AttachmentName { get; set; }
        public string AttachmentType { get; set; }
        public long AttachmentSize { get; set; }
        // Локальная копия файла (у отправителя — исходный путь, у получателя — скачанная копия).
        public string AttachmentLocal { get; set; }
        // "" — готово, "uploading" — отправляется, "failed" — не удалось отправить/скачать.
        public string AttachmentState { get; set; }
        public bool HasAttachment { get { return !string.IsNullOrEmpty(AttachmentUrl) || !string.IsNullOrEmpty(AttachmentLocal); } }
        public string AttachmentKind
        {
            get
            {
                string t = (AttachmentType ?? "").ToLowerInvariant();
                if (t.StartsWith("image/")) return "image";
                if (t.StartsWith("video/")) return "video";
                string ext = (Path.GetExtension(AttachmentName ?? "") ?? "").ToLowerInvariant();
                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".gif" || ext == ".webp" || ext == ".bmp") return "image";
                if (ext == ".mp4" || ext == ".mov" || ext == ".webm" || ext == ".mkv" || ext == ".avi") return "video";
                return "file";
            }
        }
    }

    public enum ContactStatus { None = 0, PendingOut = 1, PendingIn = 2, Accepted = 3 }

    public class ChatContact
    {
        public string Nick { get; set; }
        public ContactStatus Status { get; set; }
        public int Unread { get; set; }
        public string LastText { get; set; }
        public long LastTs { get; set; }
        public string PendingId { get; set; }
        public bool Favorite { get; set; }
        public ImageSource Avatar { get; set; }
        public bool AvatarArmed { get; set; }
        // runtime only
        public string LastNtfyId { get; set; }
    }

    public class ChatService
    {
        public static ChatService Instance { get; private set; }
        public static readonly string Relay = "https://ntfy.sh";
        /// <summary>Особый контакт «Избранное»: личные заметки игрока (пишет только сам себе).</summary>
        public const string FavoritesKey = "__favorites__";
        public const string FavoritesTitle = "Избранное";
        /// <summary>Особый контакт «Аэро»: ИИ-маскот лаунчера. Отвечает локально, без сети.</summary>
        public const string AeroKey = "__aero__";
        public const string AeroTitle = "Аэро";

        private readonly object _lock = new object();
        private DispatcherTimer _timer;
        private bool _polling;
        private int _pollGen;
        private int _generation;
        private string _me;
        private string _inboxLastId;
        private string _activeNick;
        private readonly HashSet<string> _seenInbox = new HashSet<string>();
        private const int MaxSeenInbox = 500;
        private readonly List<string> _seenOrder = new List<string>();
        private readonly Dictionary<string, List<ChatMessage>> _history = new Dictionary<string, List<ChatMessage>>(StringComparer.OrdinalIgnoreCase);

        public ObservableCollection<ChatContact> Contacts { get; private set; }
        public ObservableCollection<ChatMessage> ActiveMessages { get; private set; }
        public ObservableCollection<ChatContact> Requests { get; private set; }
        public ChatContact Active { get; private set; }
        public event Action Changed;
        public event Action<ChatContact, ChatMessage> Incoming;
        public event Action<ChatContact> RequestArrived;
        public static event Action<string> AttachmentFailed;
        /// <summary>Собирает мод-пак по тексту запроса (передаётся окном с учётом папки игры и версии). Возвращает результат.</summary>
        public Func<string, AeroModpackService.PackResult> ModpackBuilder;

        public ChatService()
        {
            Contacts = new ObservableCollection<ChatContact>();
            Requests = new ObservableCollection<ChatContact>();
            ActiveMessages = new ObservableCollection<ChatMessage>();
            Instance = this;
        }

        public string Me { get { return _me ?? ""; } }
        public bool Running { get { return _timer != null || _bgTimer != null; } }

        // ---------- Settings ----------
        public bool NotifySound = true;
        public bool NotificationBanner = true;
        public bool ShowMessageTime = true;
        public bool ShowContactSample = true;
        public bool AutoUpdate = true;

        private void LoadSettings()
        {
            NotifySound = true;
            NotificationBanner = true;
            ShowMessageTime = true;
            ShowContactSample = true;
            AutoUpdate = true;
            try
            {
                Dictionary<string, object> o = Json.FromJson<Dictionary<string, object>>(File.ReadAllText(SettingsFile, Encoding.UTF8));
                if (o == null) return;
                object v = null;
                if (o.TryGetValue("chatNotifySound", out v) && v != null) NotifySound = Convert.ToBoolean(v, System.Globalization.CultureInfo.InvariantCulture);
                if (o.TryGetValue("chatNotificationBanner", out v) && v != null) NotificationBanner = Convert.ToBoolean(v, System.Globalization.CultureInfo.InvariantCulture);
                if (o.TryGetValue("chatMessageTime", out v) && v != null) ShowMessageTime = Convert.ToBoolean(v, System.Globalization.CultureInfo.InvariantCulture);
                if (o.TryGetValue("chatContactSample", out v) && v != null) ShowContactSample = Convert.ToBoolean(v, System.Globalization.CultureInfo.InvariantCulture);
                if (o.TryGetValue("chatAutoUpdate", out v) && v != null) AutoUpdate = Convert.ToBoolean(v, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch { }
        }

        private void SaveSettings()
        {
            try
            {
                Dictionary<string, object> o = new Dictionary<string, object>();
                try { o = Json.FromJson<Dictionary<string, object>>(File.ReadAllText(SettingsFile, Encoding.UTF8)); } catch { }
                if (o == null) o = new Dictionary<string, object>();
                o["chatNotifySound"] = NotifySound;
                o["chatNotificationBanner"] = NotificationBanner;
                o["chatMessageTime"] = ShowMessageTime;
                o["chatContactSample"] = ShowContactSample;
                o["chatAutoUpdate"] = AutoUpdate;
                File.WriteAllText(SettingsFile, Json.ToJson(o), new UTF8Encoding(false));
            }
            catch { }
        }

        public void SaveChatSettings() { SaveSettings(); }

        /// <summary>Просит UI перерисоваться (например, после фоновой догрузки вложения).</summary>
        public void TriggerChanged() { RaiseChanged(); }

        public void SetAutoUpdate(bool on)
        {
            if (AutoUpdate == on) return;
            AutoUpdate = on;
            int interval = on ? 2300 : 15000;
            if (_bgTimer != null) _bgTimer.Change(0, interval);
            if (_timer != null) _timer.Interval = TimeSpan.FromMilliseconds(interval);
            SaveSettings();
        }

        public void RefreshInbox() { PollAsync(); }

        public void ClearHistory(string nick)
        {
            ChatContact c = Find(nick);
            if (c == null) return;
            History(c.Nick).Clear();
            c.LastText = "";
            c.LastTs = 0;
            c.Unread = 0;
            if (Active == c) ActiveMessages.Clear();
            Save();
            RaiseChanged();
        }

        public void ResetContacts()
        {
            if (string.IsNullOrEmpty(_me)) return;
            foreach (ChatContact c in Contacts.ToList())
            {
                try { File.Delete(MessagesFile(c.Nick)); } catch { }
            }
            Contacts.Clear();
            Requests.Clear();
            _history.Clear();
            _activeNick = null;
            Active = null;
            ActiveMessages.Clear();
            _seenInbox.Clear();
            EnsureFavoritesContact();
            EnsureAeroContact();
            Save();
            RaiseChanged();
        }

        public static bool IsValidNick(string n)
        {
            n = (n ?? "").Trim();
            if (n.Length < 3 || n.Length > 16) return false;
            foreach (char c in n)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';
                if (!ok) return false;
            }
            return true;
        }

        public bool BackgroundMode;

        private Timer _bgTimer;

        private string SettingsFile { get { return Path.Combine(AppPaths.AppDirectory, "chat-settings.json"); } }

        public void Start(string me)
        {
            me = (me ?? "").Trim();
            if (!IsValidNick(me)) return;
            if (string.Equals(_me, me, StringComparison.OrdinalIgnoreCase) && (_timer != null || _bgTimer != null)) return;
            bool nickChanged = !string.IsNullOrEmpty(_me) && !string.Equals(_me, me, StringComparison.OrdinalIgnoreCase);
            StopInternal();
            if (nickChanged)
            {
                // Ник поменялся: сохраняем состояние старого профиля и полностью сбрасываем активный чат,
                // иначе окно остаётся на переписке старого ника и сообщения теряются.
                try { Save(); } catch { }
                _activeNick = null;
                Active = null;
                ActiveMessages.Clear();
                _inboxLastId = null;
                _seenInbox.Clear();
                _seenOrder.Clear();
                _history.Clear();
                Contacts.Clear();
                Requests.Clear();
            }
            _me = me;
            _generation++;
            LoadSettings();
            Load();
            EnsureFavoritesContact();
            EnsureAeroContact();
            int interval = AutoUpdate ? 2300 : 15000;
            if (BackgroundMode)
            {
                _bgTimer = new Timer(o => { PollAsync(); }, null, 300, interval);
            }
            else
            {
                _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(interval) };
                _timer.Tick += (s, e) => { PollAsync(); };
                _timer.Start();
            }
            PollAsync();
            RaiseChanged();
        }

        public void Stop()
        {
            StopInternal();
            Save();
        }

        private void StopInternal()
        {
            if (_timer != null) { try { _timer.Stop(); } catch { } _timer = null; }
            if (_bgTimer != null) { try { _bgTimer.Dispose(); } catch { } _bgTimer = null; }
            _generation++;
            _polling = false;
        }

        public static string HashTopic(string input)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < 10; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static string InboxTopic(string nick)
        {
            return "aerochat-inbox-" + HashTopic("inbox|" + (nick ?? "").ToLowerInvariant());
        }

        public static string PairTopic(string a, string b)
        {
            string[] s = { (a ?? "").ToLowerInvariant(), (b ?? "").ToLowerInvariant() };
            Array.Sort(s, StringComparer.Ordinal);
            return "aerochat-pair-" + HashTopic("pair|" + s[0] + "|" + s[1]);
        }

        private static long Now { get { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; } }

        private void RaiseChanged()
        {
            Action c = Changed;
            if (c != null) c();
        }

        // ---------- Contacts ----------
        public ChatContact Find(string nick)
        {
            if (string.IsNullOrEmpty(nick)) return null;
            foreach (ChatContact c in Contacts)
                if (string.Equals(c.Nick, nick, StringComparison.OrdinalIgnoreCase)) return c;
            return null;
        }

        public bool IsFavoritesContact(ChatContact c)
        {
            return c != null && string.Equals(c.Nick, FavoritesKey, StringComparison.Ordinal);
        }

        public ChatContact FavoritesContact()
        {
            return Find(FavoritesKey);
        }

        private void EnsureFavoritesContact()
        {
            ChatContact f = FavoritesContact();
            if (f == null)
            {
                f = new ChatContact { Nick = FavoritesKey, Status = ContactStatus.Accepted, Favorite = true, LastText = "", LastTs = 0 };
                f.Avatar = MakeStarAvatar();
                f.AvatarArmed = true;
                Contacts.Insert(0, f);
                Save();
                RaiseChanged();
            }
            else
            {
                if (f.Status != ContactStatus.Accepted) f.Status = ContactStatus.Accepted;
                if (!f.Favorite) f.Favorite = true;
                if (f.Avatar == null) { f.Avatar = MakeStarAvatar(); f.AvatarArmed = true; }
            }
        }

        private static BitmapSource MakeStarAvatar()
        {
            try
            {
                DrawingVisual dv = new DrawingVisual();
                using (DrawingContext dc = dv.RenderOpen())
                {
                    LinearGradientBrush bg = new LinearGradientBrush(Color.FromRgb(255, 209, 92), Color.FromRgb(243, 156, 18), 90);
                    dc.DrawEllipse(bg, new Pen(Brushes.White, 2.0), new Point(32, 32), 30, 30);
                    FormattedText ft = new FormattedText("★", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface(new FontFamily("Segoe UI Symbol"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 34, Brushes.White);
                    dc.DrawText(ft, new Point((64 - ft.Width) / 2, (64 - ft.Height) / 2));
                }
                RenderTargetBitmap rtb = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                PngBitmapEncoder enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                BitmapImage bi = new BitmapImage();
                using (MemoryStream ms = new MemoryStream())
                {
                    enc.Save(ms);
                    ms.Position = 0;
                    bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.StreamSource = ms; bi.EndInit();
                }
                bi.Freeze();
                return bi;
            }
            catch { return null; }
        }

        public bool IsAeroContact(ChatContact c)
        {
            return c != null && string.Equals(c.Nick, AeroKey, StringComparison.Ordinal);
        }

        public ChatContact AeroContact()
        {
            return Find(AeroKey);
        }

        private void EnsureAeroContact()
        {
            ChatContact a = AeroContact();
            if (a == null)
            {
                a = new ChatContact { Nick = AeroKey, Status = ContactStatus.Accepted, Favorite = false, LastText = "Привет! Я Аэро — маскот AeroLauncher. Спроси меня про лаунчер.", LastTs = Now };
                a.Avatar = LoadAeroAvatar();
                a.AvatarArmed = true;
                Contacts.Insert(0, a);
                Save();
                RaiseChanged();
            }
            else
            {
                if (a.Status != ContactStatus.Accepted) a.Status = ContactStatus.Accepted;
                if (!a.AvatarArmed || a.Avatar == null) { a.Avatar = LoadAeroAvatar(); a.AvatarArmed = true; }
            }
        }

        private static BitmapSource LoadAeroAvatar()
        {
            try
            {
                string path = Path.Combine(AppPaths.AssetsDirectory, "aero-mascot-avatar.jpg");
                if (File.Exists(path))
                {
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(path, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { }
            return MakeLetterAvatar("Аэро");
        }

        public void SendRequest(string nick)
        {
            nick = (nick ?? "").Trim();
            if (string.IsNullOrEmpty(_me) || !IsValidNick(nick)) return;
            if (IsMe(nick)) return;
            if (string.Equals(nick, FavoritesKey, StringComparison.OrdinalIgnoreCase)) return;
            if (string.Equals(nick, AeroKey, StringComparison.OrdinalIgnoreCase)) return;
            if (Find(nick) != null) return;
            string reqId = Guid.NewGuid().ToString("N");
            ChatContact c = new ChatContact { Nick = nick, Status = ContactStatus.PendingOut, LastText = "", LastTs = Now, PendingId = reqId };
            Contacts.Add(c);
            Save();
            EnsureAvatar(nick);
            RaiseChanged();
            PublishAsync(InboxTopic(nick), new Dictionary<string, object>
            {
                { "kind", "req" }, { "from", _me }, { "to", nick },
                { "id", reqId }, { "ts", Now }
            });
        }

        public void ToggleFavorite(string nick)
        {
            ChatContact c = Find(nick);
            if (c == null || c.Status != ContactStatus.Accepted || IsFavoritesContact(c) || IsAeroContact(c)) return;
            c.Favorite = !c.Favorite;
            Save();
            RaiseChanged();
        }

        public List<ChatContact> FavoriteContacts()
        {
            return Contacts.Where(c => c.Status == ContactStatus.Accepted && c.Favorite && !IsFavoritesContact(c) && !IsAeroContact(c))
                .OrderByDescending(c => c.LastTs).ThenBy(c => c.Nick).ToList();
        }

        public List<ChatContact> OtherContacts()
        {
            return Contacts.Where(c => c.Status == ContactStatus.Accepted && !c.Favorite && !IsFavoritesContact(c) && !IsAeroContact(c))
                .OrderByDescending(c => c.LastTs).ThenBy(c => c.Nick).ToList();
        }

        public void AcceptRequest(string nick)
        {
            ChatContact c = Find(nick);
            if (c == null) return;
            string pid = c.PendingId ?? "";
            c.Status = ContactStatus.Accepted;
            c.PendingId = null;
            Requests.Remove(c);
            Save();
            EnsureAvatar(c.Nick);
            RaiseChanged();
            PublishAsync(InboxTopic(c.Nick), new Dictionary<string, object>
            {
                { "kind", "acc" }, { "from", _me }, { "to", c.Nick }, { "pid", pid },
                { "id", Guid.NewGuid().ToString("N") }, { "ts", Now }
            });
        }

        public void DeclineRequest(string nick)
        {
            ChatContact c = Find(nick);
            if (c == null) return;
            c.Status = ContactStatus.None;
            Requests.Remove(c);
            Contacts.Remove(c);
            _history.Remove(c.Nick);
            try { File.Delete(MessagesFile(c.Nick)); } catch { }
            if (Active == c) { Active = null; ActiveMessages.Clear(); }
            Save();
            RaiseChanged();
            PublishAsync(InboxTopic(c.Nick), new Dictionary<string, object>
            {
                { "kind", "dec" }, { "from", _me }, { "to", c.Nick },
                { "id", Guid.NewGuid().ToString("N") }, { "ts", Now }
            });
        }

        public void RemoveContact(string nick)
        {
            ChatContact c = Find(nick);
            if (c == null || IsFavoritesContact(c) || IsAeroContact(c)) return;
            Contacts.Remove(c);
            Requests.Remove(c);
            _history.Remove(c.Nick);
            try { File.Delete(MessagesFile(c.Nick)); } catch { }
            if (Active == c) { Active = null; ActiveMessages.Clear(); }
            Save();
            RaiseChanged();
        }

        // ---------- Active conversation ----------
        public void OpenContact(string nick)
        {
            ChatContact c = Find(nick);
            if (c == null) return;
            if (IsAeroContact(c))
            {
                List<ChatMessage> aeroHist = History(c.Nick);
                if (aeroHist.Count == 0)
                {
                    ChatMessage hello = new ChatMessage
                    {
                        Id = Guid.NewGuid().ToString("N"), From = AeroKey, Ts = Now, Mine = false,
                        Text = "Привет! Я Аэро — стеклянный куб и маскот AeroLauncher. Спроси меня про версии, моды, скины, сборки, аккаунты или просто поздоровайся."
                    };
                    aeroHist.Add(hello);
                    c.LastText = hello.Text;
                    c.LastTs = hello.Ts;
                }
            }
            _activeNick = c.Nick;
            Active = c;
            c.Unread = 0;
            ActiveMessages.Clear();
            List<ChatMessage> list = History(c.Nick);
            foreach (ChatMessage m in list) ActiveMessages.Add(m);
            Save();
            RaiseChanged();
        }

        public int UnreadTotal()
        {
            int n = 0;
            foreach (ChatContact c in Contacts) n += c.Unread;
            return n;
        }

        public int RequestCount()
        {
            int n = 0;
            foreach (ChatContact c in Contacts) if (c.Status == ContactStatus.PendingIn) n++;
            return n;
        }

        public void CloseActive()
        {
            _activeNick = null;
            Active = null;
            ActiveMessages.Clear();
            RaiseChanged();
        }

        public bool SendMessage(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0 || Active == null || string.IsNullOrEmpty(_me)) return false;
            ChatContact c = Active;
            if (c.Status != ContactStatus.Accepted) return false;

            string id = Guid.NewGuid().ToString("N");
            ChatMessage m = new ChatMessage { Id = id, From = _me, Text = text, Ts = Now, Mine = true };
            History(c.Nick).Add(m);
            ActiveMessages.Add(m);
            c.LastText = text;
            c.LastTs = m.Ts;
            Save();
            RaiseChanged();
            // Заметки «Избранного» — только локально, никуда не отправляются.
            if (IsFavoritesContact(c)) return true;
            // Аэро отвечает локально, без сети.
            if (IsAeroContact(c)) { ScheduleAeroReply(c, text, false); return true; }
            PublishAsync(PairTopic(_me, c.Nick), new Dictionary<string, object>
            {
                { "kind", "msg" }, { "from", _me }, { "to", c.Nick },
                { "id", id }, { "ts", m.Ts }, { "text", text }
            });
            return true;
        }

        /// <summary>Сборка мод-пака по просьбе игрока: Аэро приветствует, фоновый поиск на Modrinth и скачивание, затем отчёт.</summary>
        private void BuildModpackAsync(int gen, string text, string asker)
        {
            string body = AeroChatBrain.StripAddress(text);
            List<string> topics = AeroModpackService.DetectTopics(body);
            PostAero(gen, AeroChatBrain.ModpackIntro(topics));
            Task.Run(() =>
            {
                AeroModpackService.PackResult res = null;
                try
                {
                    Func<string, AeroModpackService.PackResult> builder = ModpackBuilder;
                    if (builder != null)
                        res = builder(body);
                    else
                        res = new AeroModpackService.PackResult { Error = "не настроена папка сборки" };
                }
                catch (Exception ex)
                {
                    res = new AeroModpackService.PackResult { Error = ex.Message };
                }
                string report = AeroChatBrain.ModpackReport(topics, res != null ? res.Titles : null, res != null ? res.Error : "ошибка", res != null ? res.BuildName : "");
                int delay = 600 + Math.Min(1400, report.Length * 8);
                try { Thread.Sleep(delay); } catch { }
                PostAero(gen, report);
            });
        }

        /// <summary>Нажёт сообщение от Аэро в текущую переписку и поднимет событие.</summary>
        private void PostAero(int gen, string reply)
        {
            RunOnUi(() =>
            {
                if (gen != _generation) return;
                ChatContact cc = Find(AeroKey);
                if (cc == null) return;
                ChatMessage m = new ChatMessage { Id = Guid.NewGuid().ToString("N"), From = AeroKey, Text = reply, Ts = Now, Mine = false };
                History(AeroKey).Add(m);
                cc.LastText = reply;
                cc.LastTs = m.Ts;
                bool isActive = Active == cc && string.Equals(_activeNick, AeroKey, StringComparison.OrdinalIgnoreCase);
                if (isActive) { ActiveMessages.Add(m); cc.Unread = 0; }
                else cc.Unread++;
                Save();
                RaiseChanged();
                Action<ChatContact, ChatMessage> inc = Incoming;
                if (inc != null) inc(cc, m);
            });
        }
        /// <summary>Локальный ответ Аэро: считается в фоне, приходит с небольшой задержкой.</summary>
        private void ScheduleAeroReply(ChatContact c, string text, bool attachment)
        {
            if (c == null) return;
            string asker = _me ?? "";
            int gen = _generation;
            Task.Run(() =>
            {
                string reply;
                if (attachment)
                {
                    reply = "Спасибо! Вложения я пока не разбираю — опиши вопрос словами, и я подскажу.";
                }
                else if (AeroChatBrain.IsModpackRequest(text))
                {
                    BuildModpackAsync(gen, text, asker);
                    return;
                }
                else
                {
                    try { reply = AeroChatBrain.Ask(text, asker); }
                    catch { reply = null; }
                    if (string.IsNullOrWhiteSpace(reply)) reply = "Ой, мои стеклянные мозги что-то заклинило… Попробуй ещё раз.";
                }
                int delay = 600 + Math.Min(1800, (reply ?? "").Length * 10);
                try { Thread.Sleep(delay); } catch { }
                RunOnUi(() =>
                {
                    if (gen != _generation) return;
                    ChatContact cc = Find(AeroKey);
                    if (cc == null) return;
                    ChatMessage m = new ChatMessage { Id = Guid.NewGuid().ToString("N"), From = AeroKey, Text = reply, Ts = Now, Mine = false };
                    History(AeroKey).Add(m);
                    cc.LastText = reply;
                    cc.LastTs = m.Ts;
                    bool isActive = Active == cc && string.Equals(_activeNick, AeroKey, StringComparison.OrdinalIgnoreCase);
                    if (isActive) { ActiveMessages.Add(m); cc.Unread = 0; }
                    else cc.Unread++;
                    Save();
                    RaiseChanged();
                    Action<ChatContact, ChatMessage> inc = Incoming;
                    if (inc != null) inc(cc, m);
                });
            });
        }

        private List<ChatMessage> History(string nick)
        {
            List<ChatMessage> list;
            if (!_history.TryGetValue(nick, out list))
            {
                list = LoadMessagesFile(nick);
                _history[nick] = list;
            }
            return list;
        }

        // ---------- Вложения (фото, видео, файлы) ----------
        public const long MaxAttachmentBytes = 100L * 1024 * 1024;
        public const string CatboxApi = "https://catbox.moe/user/api.php";
        public const string PomfApi = "https://pomf.lain.la/upload.php";
        public static event Action<string, int> UploadProgress;

        private static void ReportUpload(string id, int percent)
        {
            Action<string, int> h = UploadProgress;
            if (h != null) { try { h(id, percent); } catch { } }
        }

        /// <summary>Отправляет вложение в переписку. Файл загружается на хостинг, собеседнику уходит только ссылка.</summary>
        public bool SendAttachment(string localPath, string originalName, string caption = null)
        {
            if (string.IsNullOrEmpty(localPath) || Active == null || string.IsNullOrEmpty(_me)) return false;
            ChatContact c = Active;
            if (c.Status != ContactStatus.Accepted) return false;
            FileInfo fi;
            try { fi = new FileInfo(localPath); } catch { return false; }
            if (!fi.Exists) return false;
            if (fi.Length <= 0 || fi.Length > MaxAttachmentBytes) return false;
            string name = string.IsNullOrWhiteSpace(originalName) ? fi.Name : originalName;
            string mime = GuessMime(name);
            string text = (caption ?? "").Trim();
            string id = Guid.NewGuid().ToString("N");
            ChatMessage m = new ChatMessage
            {
                Id = id, From = _me, Text = text, Ts = Now, Mine = true,
                AttachmentName = name, AttachmentType = mime, AttachmentSize = fi.Length,
                AttachmentLocal = localPath, AttachmentState = "uploading"
            };
            History(c.Nick).Add(m);
            if (ActiveMessages != null && !ActiveMessages.Contains(m)) ActiveMessages.Add(m);
            c.LastText = AttachmentPreview(m);
            c.LastTs = m.Ts;
            Save();
            RaiseChanged();
            // Заметки «Избранного» — только локально, никуда не отправляются.
            if (IsFavoritesContact(c)) { m.AttachmentState = ""; Save(); RaiseChanged(); return true; }
            // Аэро вложения не разбирает: файл остаётся локально, он отвечает текстом.
            if (IsAeroContact(c)) { m.AttachmentState = ""; Save(); RaiseChanged(); ScheduleAeroReply(c, null, true); return true; }
            string topic = PairTopic(_me, c.Nick);
            string nick = c.Nick;
            long size = fi.Length;
            Task.Run(() =>
            {
                try
                {
                    string url = UploadToHosting(localPath, id + Path.GetExtension(name), id);
                    if (string.IsNullOrEmpty(url)) throw new Exception("хостинг не ответил");
                    RunOnUi(() =>
                    {
                        m.AttachmentUrl = url;
                        m.AttachmentState = "";
                        Save();
                        RaiseChanged();
                    });
                    PublishAttachment(topic, nick, id, m.Ts, url, name, mime, size, text);
                }
                catch (Exception ex)
                {
                    RunOnUi(() =>
                    {
                        m.AttachmentState = "failed";
                        Save();
                        RaiseChanged();
                        Action<string> fail = AttachmentFailed;
                        if (fail != null) fail(ex.Message);
                    });
                }
            });
            return true;
        }

        /// <summary>Повторная попытка отправить вложение, которое не удалось загрузить.</summary>
        public void RetryAttachment(ChatMessage m)
        {
            if (m == null || !m.Mine || string.IsNullOrEmpty(m.AttachmentLocal) || Active == null) return;
            string local = m.AttachmentLocal;
            string name = m.AttachmentName ?? Path.GetFileName(local);
            m.AttachmentState = "uploading";
            Save();
            RaiseChanged();
            string id = m.Id;
            string topic = PairTopic(_me, Active.Nick);
            string nick = Active.Nick;
            long ts = m.Ts;
            string mime = m.AttachmentType ?? GuessMime(name);
            long size = m.AttachmentSize;
            string caption = m.Text ?? "";
            Task.Run(() =>
            {
                try
                {
                    string url = UploadToHosting(local, id + Path.GetExtension(name), id);
                    if (string.IsNullOrEmpty(url)) throw new Exception("хостинг не ответил");
                    RunOnUi(() => { m.AttachmentUrl = url; m.AttachmentState = ""; Save(); RaiseChanged(); });
                    PublishAttachment(topic, nick, id, ts, url, name, mime, size, caption);
                }
                catch (Exception ex)
                {
                    RunOnUi(() =>
                    {
                        m.AttachmentState = "failed"; Save(); RaiseChanged();
                        Action<string> fail = AttachmentFailed;
                        if (fail != null) fail(ex.Message);
                    });
                }
            });
        }

        public static void PublishAttachment(string topic, string to, string id, long ts, string url, string name, string mime, long size, string caption)
        {
            PublishAsync(topic, new Dictionary<string, object>
            {
                { "kind", "file" }, { "from", ChatService.Instance != null ? ChatService.Instance.Me : "" }, { "to", to ?? "" },
                { "id", id }, { "ts", ts }, { "url", url }, { "name", name ?? "" },
                { "mime", mime ?? "" }, { "size", size }, { "text", caption ?? "" }
            });
        }

        // Кэш вложений для получателя: <Корень>\chat-files\<id><расширение>
        public static string FilesDir
        {
            get { return Path.Combine(AppPaths.AppDirectory, "chat-files"); }
        }

        private static string CachedAttachmentPath(string id, string name)
        {
            string ext = "";
            try { ext = Path.GetExtension(name ?? ""); } catch { }
            if (ext.Length > 10) ext = "";
            return Path.Combine(FilesDir, ((id ?? "file").Length > 40 ? id.Substring(0, 40) : (id ?? "file")) + ext);
        }

        /// <summary>Фоновая догрузка полученного вложения в кэш чата (не блокирует UI; статус виден по AttachmentLocal/AttachmentState).</summary>
        public void StartAttachmentDownload(ChatMessage m)
        {
            if (m == null || string.IsNullOrEmpty(m.AttachmentUrl)) return;
            if (!string.IsNullOrEmpty(m.AttachmentLocal) && File.Exists(m.AttachmentLocal)) return;
            if (m.AttachmentState == "downloading") return;
            m.AttachmentState = "downloading";
            Task.Run(() => { EnsureAttachmentDownloaded(m); });
        }

        /// <summary>Скачивает вложение (если ещё не скачано) и возвращает локальный путь. Ставит AttachmentLocal.</summary>
        public string EnsureAttachmentDownloaded(ChatMessage m)
        {
            if (m == null) return null;
            if (!string.IsNullOrEmpty(m.AttachmentLocal) && File.Exists(m.AttachmentLocal)) { if (m.AttachmentState == "downloading") { m.AttachmentState = ""; } return m.AttachmentLocal; }
            if (string.IsNullOrEmpty(m.AttachmentUrl)) return null;
            string cached = CachedAttachmentPath(m.Id, m.AttachmentName);
            try
            {
                if (File.Exists(cached) && new FileInfo(cached).Length > 0)
                {
                    m.AttachmentLocal = cached;
                    m.AttachmentState = "";
                    return cached;
                }
            }
            catch { }
            try
            {
                Directory.CreateDirectory(FilesDir);
                string tmp = cached + ".part";
                using (System.Net.Http.HttpResponseMessage resp = HttpUtil.Client.GetAsync(m.AttachmentUrl, System.Net.Http.HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
                {
                    resp.EnsureSuccessStatusCode();
                    using (Stream input = resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                    using (FileStream output = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
                        input.CopyTo(output);
                }
                if (File.Exists(cached)) File.Delete(cached);
                File.Move(tmp, cached);
                RunOnUi(() =>
                {
                    m.AttachmentLocal = cached;
                    m.AttachmentState = "";
                    Save();
                    RaiseChanged();
                });
                return cached;
            }
            catch
            {
                RunOnUi(() => { m.AttachmentState = "failed"; RaiseChanged(); });
                return null;
            }
        }

        /// <summary>Загружает файл на бесплатный хостинг (catbox.moe, при сбое — pomf.lain.la). Возвращает прямую ссылку.</summary>
        public static string UploadToHosting(string localPath, string fileName, string reportId)
        {
            // pomf.lain.la — основной: и загрузка, и скачивание по ссылке доступны из РФ.
            try
            {
                // pomf.lain.la: files[] + format=json, ответ — JSON с массивом files[].url.
                string url = UploadMultipart("files[]", null,
                    new[] { new KeyValuePair<string, string>("format", "json") }, PomfApi, localPath, reportId);
                string parsed = ParsePomfUrl(url);
                if (IsHttpUrl(parsed)) return parsed.Trim();
            }
            catch { }
            try
            {
                // catbox.moe: reqtype=fileupload + файл в поле fileToUpload, ответ — готовая ссылка.
                string url = UploadMultipart("fileToUpload", fileName,
                    new[] { new KeyValuePair<string, string>("reqtype", "fileupload") }, CatboxApi, localPath, reportId);
                if (IsHttpUrl(url)) return url.Trim();
            }
            catch { }
            return null;
        }

        private static bool IsHttpUrl(string s)
        {
            return !string.IsNullOrWhiteSpace(s) && (s.Trim().StartsWith("https://", StringComparison.OrdinalIgnoreCase) || s.Trim().StartsWith("http://", StringComparison.OrdinalIgnoreCase));
        }

        private static string ParsePomfUrl(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                Dictionary<string, object> o = Json.Obj(json);
                List<object> files = Json.List(o, "files");
                if (files.Count > 0)
                {
                    Dictionary<string, object> f = files[0] as Dictionary<string, object>;
                    if (f != null) { string u = Json.S(f, "url", ""); if (IsHttpUrl(u)) return u.Trim(); }
                }
            }
            catch { }
            return null;
        }

        private static string UploadMultipart(string fieldName, string fileName, KeyValuePair<string, string>[] fields, string apiUrl, string filePath, string reportId)
        {
            using (System.Net.Http.MultipartFormDataContent form = new System.Net.Http.MultipartFormDataContent())
            {
                if (fields != null)
                {
                    foreach (KeyValuePair<string, string> kv in fields)
                        form.Add(new System.Net.Http.StringContent(kv.Value ?? ""), kv.Key);
                }
                FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                try
                {
                    long total = fs.Length;
                    System.Net.Http.StreamContent sc = new System.Net.Http.StreamContent(fs);
                    sc.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(GuessMime(filePath));
                    ProgressHttpContent pc = new ProgressHttpContent(sc, total, reportId);
                    string uploadName = string.IsNullOrEmpty(fileName) ? Path.GetFileName(filePath) : fileName;
                    form.Add(pc, fieldName ?? "file", uploadName);
                    using (HttpResponseMessage resp = HttpUtil.Client.PostAsync(apiUrl, form).GetAwaiter().GetResult())
                    {
                        resp.EnsureSuccessStatusCode();
                        return resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    }
                }
                finally { fs.Dispose(); }
            }
        }

        /// <summary>HttpContent-обёртка, которая считает отправленные байты и при этом повторяет заголовки исходного StreamContent.</summary>
        private class ProgressHttpContent : HttpContent
        {
            private readonly HttpContent _inner;
            private readonly long _total;
            private readonly string _id;
            public ProgressHttpContent(HttpContent inner, long total, string id)
            {
                _inner = inner; _total = total; _id = id;
            }
            protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext context)
            {
                return Task.Run(async () =>
                {
                    byte[] buffer = new byte[65536];
                    long done = 0;
                    int last = -1;
                    using (Stream src = await _inner.ReadAsStreamAsync().ConfigureAwait(false))
                    {
                        int read;
                        while ((read = await src.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                        {
                            await stream.WriteAsync(buffer, 0, read).ConfigureAwait(false);
                            done += read;
                            if (_total > 0)
                            {
                                int pct = (int)Math.Min(99, done * 100 / _total);
                                if (pct != last) { last = pct; ReportUpload(_id, pct); }
                            }
                        }
                    }
                    if (last != 100) ReportUpload(_id, 100);
                });
            }
            protected override bool TryComputeLength(out long length)
            {
                length = _total;
                return true;
            }
            protected override void Dispose(bool disposing)
            {
                if (disposing) _inner.Dispose();
                base.Dispose(disposing);
            }
        }

        public static string GuessMime(string name)
        {
            string ext = (Path.GetExtension(name ?? "") ?? "").ToLowerInvariant();
            switch (ext)
            {
                case ".png": return "image/png";
                case ".jpg": case ".jpeg": return "image/jpeg";
                case ".gif": return "image/gif";
                case ".webp": return "image/webp";
                case ".bmp": return "image/bmp";
                case ".mp4": return "video/mp4";
                case ".mov": return "video/quicktime";
                case ".webm": return "video/webm";
                case ".mkv": return "video/x-matroska";
                case ".avi": return "video/x-msvideo";
                case ".mp3": return "audio/mpeg";
                case ".wav": return "audio/wav";
                case ".ogg": return "audio/ogg";
                case ".pdf": return "application/pdf";
                case ".txt": return "text/plain";
                case ".zip": return "application/zip";
                case ".jar": return "application/java-archive";
                case ".json": return "application/json";
                default: return "application/octet-stream";
            }
        }

        public static string AttachmentPreview(ChatMessage m)
        {
            if (m == null) return "";
            if (!m.HasAttachment) return m.Text ?? "";
            string kind = m.AttachmentKind;
            return kind == "image" ? (string.IsNullOrEmpty(m.Text) ? "Фото" : m.Text)
                : kind == "video" ? (string.IsNullOrEmpty(m.Text) ? "Видео" : m.Text)
                : "Файл: " + (string.IsNullOrEmpty(m.AttachmentName) ? "без названия" : m.AttachmentName);
        }

        // ---------- Polling ----------
        private void AddSeenInbox(string pid)
        {
            if (string.IsNullOrEmpty(pid)) return;
            if (!_seenInbox.Add(pid)) return;
            _seenOrder.Add(pid);
            while (_seenOrder.Count > MaxSeenInbox)
            {
                _seenInbox.Remove(_seenOrder[0]);
                _seenOrder.RemoveAt(0);
            }
        }

        private bool StillCurrent(int gen, string me)
        {
            return gen == _generation && string.Equals(me, _me, StringComparison.OrdinalIgnoreCase);
        }

        private async void PollAsync()
        {
            lock (_lock) { if (_polling) return; _polling = true; }
            int gen = _generation;
            string me = _me;
            try
            {
                if (string.IsNullOrEmpty(me)) return;
                string inboxUrl = Relay + "/" + InboxTopic(me) + "/json?poll=1" + (string.IsNullOrEmpty(_inboxLastId) ? "&since=all" : "&since=" + _inboxLastId);
                string inboxBody = await TryGet(inboxUrl);
                if (!StillCurrent(gen, me)) return;
                if (!string.IsNullOrEmpty(inboxBody))
                {
                    foreach (Dictionary<string, object> m in ParseLines(inboxBody))
                    {
                        if (!StillCurrent(gen, me)) return;
                        string ntfyId = GetStr(m, "id");
                        string payload = GetStr(m, "message");
                        if (string.IsNullOrEmpty(payload)) continue;
                        Dictionary<string, object> p;
                        try { p = Json.Obj(payload); } catch { continue; }
                        string pid = GetStr(p, "id");
                        if (!string.IsNullOrEmpty(pid) && _seenInbox.Contains(pid)) continue;
                        AddSeenInbox(pid);
                        HandleInbox(p);
                        if (!string.IsNullOrEmpty(ntfyId)) _inboxLastId = ntfyId;
                    }
                }

                List<ChatContact> active = Contacts.Where(x => (x.Status == ContactStatus.Accepted || x.Status == ContactStatus.PendingOut) && !IsFavoritesContact(x) && !IsAeroContact(x)).ToList();
                foreach (ChatContact c in active)
                {
                    if (!StillCurrent(gen, me)) return;
                    string url = Relay + "/" + PairTopic(me, c.Nick) + "/json?poll=1" + (string.IsNullOrEmpty(c.LastNtfyId) ? "&since=all" : "&since=" + c.LastNtfyId);
                    string body = await TryGet(url);
                    if (!StillCurrent(gen, me)) return;
                    if (string.IsNullOrEmpty(body)) continue;
                    foreach (Dictionary<string, object> m in ParseLines(body))
                    {
                        if (!StillCurrent(gen, me)) return;
                        string ntfyId = GetStr(m, "id");
                        string payload = GetStr(m, "message");
                        if (string.IsNullOrEmpty(payload)) continue;
                        Dictionary<string, object> p;
                        try { p = Json.Obj(payload); } catch { continue; }
                        HandlePair(c, p);
                        if (!string.IsNullOrEmpty(ntfyId)) c.LastNtfyId = ntfyId;
                    }
                }
            }
            catch { }
            finally { lock (_lock) { _polling = false; } }
        }

        private void HandleInbox(Dictionary<string, object> p)
        {
            string kind = GetStr(p, "kind");
            string from = GetStr(p, "from");
            string id = GetStr(p, "id");
            if (string.IsNullOrEmpty(from) || IsMe(from)) return;

            if (kind == "req")
            {
                ChatContact c = Find(from);
                if (c == null)
                {
                    c = new ChatContact { Nick = from, Status = ContactStatus.PendingIn, PendingId = id, LastTs = Now };
                    Contacts.Add(c);
                    EnsureAvatar(from);
                    Requests.Add(c);
                    Save();
                    RaiseChanged();
                    Action<ChatContact> ra = RequestArrived;
                    if (ra != null) ra(c);
                }
                else if (c.Status == ContactStatus.PendingIn || c.Status == ContactStatus.None)
                {
                    if (c.Status == ContactStatus.None)
                    {
                        c.Status = ContactStatus.PendingIn;
                        Requests.Add(c);
                        Save();
                        RaiseChanged();
                    }
                }
            }
            else if (kind == "acc")
            {
                // Подтверждение приходит и в инбокс получателя запроса — принимаем его только для PendingOut
                // и только если pid совпадает с id нашего запроса (иначе чужой acc может «принять» переписку).
                ChatContact c = Find(from);
                if (c == null) return;
                string pid = GetStr(p, "pid");
                AcceptContact(c, pid);
            }
            else if (kind == "dec")
            {
                ChatContact c = Find(from);
                if (c != null && (c.Status == ContactStatus.PendingOut || c.Status == ContactStatus.PendingIn || c.Status == ContactStatus.None))
                {
                    Contacts.Remove(c);
                    Requests.Remove(c);
                    _history.Remove(c.Nick);
                    try { File.Delete(MessagesFile(c.Nick)); } catch { }
                    if (Active == c) { Active = null; ActiveMessages.Clear(); }
                    Save();
                    RaiseChanged();
                }
            }
        }

        private void HandlePair(ChatContact c, Dictionary<string, object> p)
        {
            string kind = GetStr(p, "kind");
            string from = GetStr(p, "from");
            string id = GetStr(p, "id");
            if (string.IsNullOrEmpty(from)) return;

            if (kind == "msg")
            {
                // Сообщения принимаем только от принятого переписки и только от самого собеседника.
                if (c.Status != ContactStatus.Accepted) return;
                if (!IsMe(from) && !string.Equals(from, c.Nick, StringComparison.OrdinalIgnoreCase)) return;
                List<ChatMessage> hist = History(c.Nick);
                string text = GetStr(p, "text");
                long ts = GetLong(p, "ts");
                if (!string.IsNullOrEmpty(id))
                {
                    foreach (ChatMessage ex in hist) if (ex.Id == id) return;
                }
                else
                {
                    // Старые полезные нагрузки без id: не плодим дубли, сверяем по отправителю, тексту и времени.
                    foreach (ChatMessage ex in hist)
                        if (string.Equals(ex.From, from, StringComparison.OrdinalIgnoreCase) && ex.Text == text && ex.Ts == ts) return;
                }
                ChatMessage m = new ChatMessage { Id = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id, From = from, Text = text, Ts = ts, Mine = IsMe(from) };
                hist.Add(m);
                if (c.LastTs == 0 || ts >= c.LastTs)
                {
                    c.LastText = text;
                    c.LastTs = ts;
                }
                if (Active == c && m.Mine == false)
                {
                    ActiveMessages.Add(m);
                    c.Unread = 0;
                }
                else if (Active == c && m.Mine == true)
                {
                    ActiveMessages.Add(m);
                }
                else if (!m.Mine)
                {
                    c.Unread++;
                }
                Save();
                RaiseChanged();
                if (!m.Mine)
                {
                    Action<ChatContact, ChatMessage> inc = Incoming;
                    if (inc != null) inc(c, m);
                }
            }
            else if (kind == "file")
            {
                // Вложение (фото, видео, файл): тот же контроль отправителя, что и для обычных сообщений.
                if (c.Status != ContactStatus.Accepted) return;
                if (!IsMe(from) && !string.Equals(from, c.Nick, StringComparison.OrdinalIgnoreCase)) return;
                string url = GetStr(p, "url");
                if (!IsHttpUrl(url)) return;
                List<ChatMessage> hist = History(c.Nick);
                long ts = GetLong(p, "ts");
                if (!string.IsNullOrEmpty(id))
                {
                    foreach (ChatMessage ex in hist) if (ex.Id == id)
                    {
                        // Своё сообщение пришло эхом из топика: подставляем ссылку, если её ещё нет.
                        if (ex.Mine && string.IsNullOrEmpty(ex.AttachmentUrl)) { ex.AttachmentUrl = url; ex.AttachmentState = ""; Save(); RaiseChanged(); }
                        return;
                    }
                }
                else
                {
                    foreach (ChatMessage ex in hist)
                        if (string.Equals(ex.From, from, StringComparison.OrdinalIgnoreCase) && ex.AttachmentUrl == url) return;
                }
                string name = GetStr(p, "name");
                if (name.Length == 0) name = "file";
                string mime = GetStr(p, "mime");
                if (mime.Length == 0) mime = GuessMime(name);
                ChatMessage m = new ChatMessage
                {
                    Id = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id,
                    From = from, Text = GetStr(p, "text"), Ts = ts, Mine = IsMe(from),
                    AttachmentUrl = url, AttachmentName = name, AttachmentType = mime,
                    AttachmentSize = GetLong(p, "size")
                };
                hist.Add(m);
                if (c.LastTs == 0 || ts >= c.LastTs)
                {
                    c.LastText = AttachmentPreview(m);
                    c.LastTs = ts;
                }
                if (Active == c) ActiveMessages.Add(m);
                if (Active == c && !m.Mine) c.Unread = 0;
                else if (!m.Mine) c.Unread++;
                Save();
                RaiseChanged();
                if (!m.Mine) StartAttachmentDownload(m);
                if (!m.Mine)
                {
                    Action<ChatContact, ChatMessage> inc = Incoming;
                    if (inc != null) inc(c, m);
                }
            }
            else if (kind == "acc")
            {
                // Подтверждение приходит только в топик пары — от собеседника (from = Ник собеседника).
                if (!string.Equals(from, c.Nick, StringComparison.OrdinalIgnoreCase)) return;
                AcceptContact(c, GetStr(p, "pid"));
            }
        }

        private void AcceptContact(ChatContact c)
        {
            AcceptContact(c, null);
        }

        private void AcceptContact(ChatContact c, string pid)
        {
            if (c == null || c.Status != ContactStatus.PendingOut) return;
            // Если у нас сохранён id запроса, а в подтверждении пришёл другой pid — это не ответ на наш запрос.
            if (!string.IsNullOrEmpty(pid) && !string.IsNullOrEmpty(c.PendingId) && !string.Equals(pid, c.PendingId, StringComparison.OrdinalIgnoreCase)) return;
            c.Status = ContactStatus.Accepted;
            c.PendingId = null;
            Requests.Remove(c);
            Save();
            EnsureAvatar(c.Nick);
            RaiseChanged();
        }

        private static async Task<string> TryGet(string url)
        {
            try
            {
                // Net4.0-HttpClient не умеет CancellationToken в GetStringAsync: ограничиваем запрос через Task.WhenAny.
                Task<string> get = HttpUtil.Client.GetStringAsync(url);
                Task done = await Task.WhenAny(get, Task.Delay(12000)).ConfigureAwait(false);
                if (done != get) return null;
                return await get.ConfigureAwait(false);
            }
            catch { return null; }
        }

        private static List<Dictionary<string, object>> ParseLines(string body)
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            if (string.IsNullOrEmpty(body)) return list;
            foreach (string line in body.Split('\n'))
            {
                string t = line.Trim();
                if (t.Length == 0) continue;
                try { list.Add(Json.Obj(t)); } catch { }
            }
            return list;
        }

        private static void PublishAsync(string topic, Dictionary<string, object> payload)
        {
            string json = Json.ToJson(payload);
            string url = Relay + "/" + topic;
            Task.Run(async () =>
            {
                // 3 попытки с нарастающей паузой; при 429 ntfy просит подождать (Retry-After).
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        using (StringContent content = new StringContent(json, Encoding.UTF8, "text/plain"))
                        using (HttpResponseMessage resp = await HttpUtil.Client.PostAsync(url, content).ConfigureAwait(false))
                    {
                        if (resp.IsSuccessStatusCode) return;
                        int code = (int)resp.StatusCode;
                        if (code == 429 || code >= 500)
                        {
                            int waitMs = 1200 * (attempt + 1);
                            if (code == 429)
                            {
                                TimeSpan retry;
                                if (resp.Headers.RetryAfter != null && resp.Headers.RetryAfter.Delta.HasValue) retry = resp.Headers.RetryAfter.Delta.Value;
                                else retry = TimeSpan.FromMilliseconds(waitMs);
                                waitMs = (int)Math.Max(1200, Math.Min(15000, retry.TotalMilliseconds));
                            }
                            await Task.Delay(waitMs).ConfigureAwait(false);
                            continue;
                        }
                        return;
                    }
                }
                catch { }
                if (attempt < 2) await Task.Delay(1000 * (attempt + 1)).ConfigureAwait(false);
            }
            });
        }

        // ---------- Avatar (round head from player's skin) ----------
        public void EnsureAvatar(string nick)
        {
            if (string.Equals(nick, FavoritesKey, StringComparison.OrdinalIgnoreCase)) return;
            if (string.Equals(nick, AeroKey, StringComparison.OrdinalIgnoreCase)) return;
            ChatContact c = Find(nick);
            if (c == null || c.AvatarArmed || string.IsNullOrEmpty(nick)) return;
            c.AvatarArmed = true;
            Task.Run(() =>
            {
                BitmapSource img = LoadHeadAvatar(nick, null);
                if (img == null)
                {
                    // Все сервисы недоступны (офлайн) — снимем флаг, чтобы аватар попробовал загрузиться позже.
                    Action reset = () =>
                    {
                        ChatContact cc = Find(nick);
                        if (cc != null && cc.Avatar == null) { cc.AvatarArmed = false; cc.Avatar = MakeLetterAvatarOnUi(nick); RaiseChanged(); }
                    };
                    RunOnUi(reset);
                    return;
                }
                RunOnUi(() =>
                {
                    ChatContact cc = Find(nick);
                    if (cc == null) return;
                    cc.Avatar = img;
                    RaiseChanged();
                });
            });
        }

        private static void RunOnUi(Action action)
        {
            if (action == null) return;
            try
            {
                if (Application.Current == null) { action(); return; }
                if (Application.Current.Dispatcher.CheckAccess()) action();
                else Application.Current.Dispatcher.BeginInvoke(action);
            }
            catch { }
        }

        private static BitmapSource MakeLetterAvatarOnUi(string nick)
        {
            BitmapSource result = null;
            RunOnUi(() => { result = MakeLetterAvatar(nick); });
            return result;
        }

        private static BitmapSource LoadHeadAvatar(string nick, Action fallback)
        {
            string[] urls = {
                "https://minotar.net/helm/" + Uri.EscapeDataString(nick) + "/64.png",
                "https://mc-heads.net/avatar/" + Uri.EscapeDataString(nick) + "/64",
                "https://crafatar.com/avatars/" + Uri.EscapeDataString(nick) + "?size=64&overlay"
            };
            foreach (string url in urls)
            {
                try
                {
                    Task<byte[]> get = HttpUtil.Client.GetByteArrayAsync(url);
                    Task done = Task.WhenAny(get, Task.Delay(6000)).GetAwaiter().GetResult();
                    if (done != get) continue;
                    byte[] data = get.GetAwaiter().GetResult();
                    if (data == null || data.Length < 200) continue;
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit(); bmp.StreamSource = new MemoryStream(data); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit(); bmp.Freeze();
                    return bmp;
                }
                catch { }
            }
            return null;
        }

        private static BitmapSource MakeLetterAvatar(string nick)
        {
            // WPF-объекты для отрисовки создаём только в UI-потоке; если вызвали из фонового — уходим на диспетчер.
            if (Application.Current != null && !Application.Current.Dispatcher.CheckAccess())
            {
                BitmapSource res = null;
                Application.Current.Dispatcher.Invoke(new Action(() => { res = MakeLetterAvatar(nick); }));
                return res;
            }
            try
            {
                string letter = string.IsNullOrEmpty(nick) ? "?" : nick.Substring(0, 1).ToUpperInvariant();
                SolidColorBrush bg = new SolidColorBrush(Color.FromRgb(72, 150, 214));
                DrawingVisual dv = new DrawingVisual();
                using (DrawingContext dc = dv.RenderOpen())
                {
                    dc.DrawEllipse(bg, null, new Point(32, 32), 32, 32);
                    FormattedText ft = new FormattedText(letter, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 38, Brushes.White);
                    dc.DrawText(ft, new Point((64 - ft.Width) / 2, (64 - ft.Height) / 2));
                }
                RenderTargetBitmap rtb = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                PngBitmapEncoder enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                BitmapImage bi = new BitmapImage();
                using (MemoryStream ms = new MemoryStream())
                {
                    enc.Save(ms);
                    ms.Position = 0;
                    bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.StreamSource = ms; bi.EndInit();
                }
                bi.Freeze();
                return bi;
            }
            catch { return null; }
        }

        private bool IsMe(string nick)
        {
            return !string.IsNullOrEmpty(_me) && string.Equals(_me, nick, StringComparison.OrdinalIgnoreCase);
        }

        // ---------- Persistence ----------
        private static string Safe(string s)
        {
            if (string.IsNullOrEmpty(s)) return "anon";
            StringBuilder sb = new StringBuilder();
            foreach (char ch in s) sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
            return sb.ToString();
        }

        private string ContactsFile { get { return Path.Combine(AppPaths.AppDirectory, "chat-" + Safe(_me) + ".json"); } }
        private string MessagesFile(string nick) { return Path.Combine(AppPaths.AppDirectory, "chat-" + Safe(_me) + "-" + Safe(nick) + ".json"); }

        private List<ChatMessage> LoadMessagesFile(string nick)
        {
            string file = MessagesFile(nick);
            foreach (string candidate in new[] { file, file + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    List<ChatMessage> list = Json.FromJson<List<ChatMessage>>(File.ReadAllText(candidate, Encoding.UTF8));
                    if (list != null) return list;
                }
                catch { }
            }
            return new List<ChatMessage>();
        }

        private void Save()
        {
            if (string.IsNullOrEmpty(_me)) return;
            try
            {
                List<object> list = new List<object>();
                foreach (ChatContact c in Contacts)
                {
                    // persist messages first
                    try { WriteAtomic(MessagesFile(c.Nick), Json.ToJson(History(c.Nick))); } catch { }
                    list.Add(new Dictionary<string, object>
                    {
                        { "nick", c.Nick }, { "status", (int)c.Status }, { "unread", c.Unread },
                        { "lastText", c.LastText ?? "" }, { "lastTs", c.LastTs }, { "pendingId", c.PendingId ?? "" },
                        { "favorite", c.Favorite }
                    });
                }
                // Переписки, которые есть в памяти, но потеряли контакт (например, после сбоя) — всё равно сохраняем.
                foreach (string key in new List<string>(_history.Keys))
                {
                    if (string.IsNullOrEmpty(key) || Find(key) != null) continue;
                    List<ChatMessage> hist = _history[key];
                    if (hist == null || hist.Count == 0) continue;
                    try { WriteAtomic(MessagesFile(key), Json.ToJson(hist)); } catch { }
                }
                Dictionary<string, object> state = new Dictionary<string, object>
                {
                    { "contacts", list },
                    { "inboxLastId", _inboxLastId ?? "" },
                    { "seenInbox", new List<string>(_seenInbox) },
                    { "activeNick", _activeNick ?? "" }
                };
                WriteAtomic(ContactsFile, Json.ToJson(state));
            }
            catch { }
        }

        private static void WriteAtomic(string path, string text)
        {
            byte[] data = new UTF8Encoding(false).GetBytes(text ?? "");
            string tmp = path + ".tmp";
            try
            {
                using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(data, 0, data.Length);
                    fs.Flush(true);
                }
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, path + ".bak"); return; }
                    catch
                    {
                        // На некоторых ФС Replace недоступен: подменяем через копию, чтобы не остаться без файла.
                        string backup = path + ".old";
                        try
                        {
                            if (File.Exists(backup)) File.Delete(backup);
                            File.Move(path, backup);
                            File.Move(tmp, path);
                            try { File.Copy(path, path + ".bak", true); } catch { }
                            try { File.Delete(backup); } catch { }
                            return;
                        }
                        catch
                        {
                            if (!File.Exists(path) && File.Exists(backup)) { try { File.Move(backup, path); } catch { } }
                            throw;
                        }
                    }
                }
                File.Move(tmp, path);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        private void Load()
        {
            // Сначала разбираем файл во временные структуры и только при успехе подменяем состояние:
            // при повреждённом/недописанном файле старые контакты и история не теряются.
            List<Dictionary<string, object>> list = null;
            string inboxLastId = null;
            string activeNick = null;
            List<string> seen = new List<string>();
            string text = null;
            foreach (string candidate in new[] { ContactsFile, ContactsFile + ".bak" })
            {
                try
                {
                    if (!File.Exists(candidate)) continue;
                    text = File.ReadAllText(candidate, Encoding.UTF8).Trim();
                    if (text.Length == 0) continue;
                    List<Dictionary<string, object>> parsedContacts = null;
                    string parsedInbox = null, parsedActive = null;
                    List<string> parsedSeen = new List<string>();
                    if (text.StartsWith("["))
                    {
                        parsedContacts = Json.FromJson<List<Dictionary<string, object>>>(text);
                    }
                    else
                    {
                        Dictionary<string, object> state = Json.FromJson<Dictionary<string, object>>(text);
                        if (state != null)
                        {
                            parsedInbox = GetStr(state, "inboxLastId");
                            parsedActive = GetStr(state, "activeNick");
                            foreach (object o in Json.List(state, "seenInbox"))
                            {
                                if (o != null) parsedSeen.Add(o.ToString());
                            }
                            object raw;
                            if (state.TryGetValue("contacts", out raw) && raw != null)
                            {
                                System.Collections.IEnumerable en = raw as System.Collections.IEnumerable;
                                if (en != null)
                                {
                                    parsedContacts = new List<Dictionary<string, object>>();
                                    foreach (object item in en)
                                    {
                                        Dictionary<string, object> d = item as Dictionary<string, object>;
                                        if (d != null) parsedContacts.Add(d);
                                    }
                                }
                            }
                        }
                    }
                    list = parsedContacts;
                    inboxLastId = parsedInbox;
                    activeNick = parsedActive;
                    seen = parsedSeen;
                    break;
                }
                catch { list = null; }
            }

            Contacts.Clear();
            Requests.Clear();
            _history.Clear();
            _inboxLastId = inboxLastId;
            _seenInbox.Clear();
            _seenOrder.Clear();
            _activeNick = activeNick;
            Active = null;
            ActiveMessages.Clear();
            if (text == null || list == null) { if (text != null) EnsureFavoritesContact(); return; }
            try
            {
                foreach (string sid in seen) AddSeenInbox(sid);
                foreach (Dictionary<string, object> o in list)
                {
                    string nick = GetStr(o, "nick");
                    if (string.IsNullOrEmpty(nick)) continue;
                    ChatContact c = new ChatContact
                    {
                        Nick = nick,
                        Status = (ContactStatus)(int)GetLong(o, "status"),
                        Unread = (int)GetLong(o, "unread"),
                        LastText = GetStr(o, "lastText"),
                        LastTs = GetLong(o, "lastTs"),
                        PendingId = GetStr(o, "pendingId"),
                        Favorite = GetBool(o, "favorite")
                    };
                    Contacts.Add(c);
                    if (c.Status == ContactStatus.PendingIn) Requests.Add(c);
                    EnsureAvatar(nick);
                }
                if (!string.IsNullOrEmpty(_activeNick))
                {
                    ChatContact act = Find(_activeNick);
                    Active = act;
                    ActiveMessages.Clear();
                    if (act != null) foreach (ChatMessage m in History(act.Nick)) ActiveMessages.Add(m);
                }
            }
            catch { }
        }

        // ---------- helpers ----------
        private static string GetStr(Dictionary<string, object> o, string key)
        {
            object v;
            if (o != null && o.TryGetValue(key, out v) && v != null) return v.ToString();
            return "";
        }

        private static long GetLong(Dictionary<string, object> o, string key)
        {
            object v;
            if (o != null && o.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToInt64(v, System.Globalization.CultureInfo.InvariantCulture); } catch { }
            }
            return 0;
        }

        private static bool GetBool(Dictionary<string, object> o, string key)
        {
            object v;
            if (o != null && o.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToBoolean(v, System.Globalization.CultureInfo.InvariantCulture); } catch { }
            }
            return false;
        }
    }
}