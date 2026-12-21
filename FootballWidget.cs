// Football fixtures desktop widget for Windows 11.
// Single file, built with the C# compiler that ships with Windows (C# 5 syntax only).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("Football Widget")]
[assembly: AssemblyProduct("Football Widget")]
[assembly: AssemblyDescription("Upcoming football fixtures on your desktop")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace FootballWidget
{
    class Competition
    {
        public string Id;
        public string Name;
        public string Short;
        public string Color;
        public bool OnByDefault;

        public Competition(string id, string name, string shortName, string color, bool onByDefault)
        {
            Id = id; Name = name; Short = shortName; Color = color; OnByDefault = onByDefault;
        }

        public static readonly Competition[] All =
        {
            new Competition("esp.1", "LaLiga", "LaLiga", "#FF5A5F", true),
            new Competition("eng.1", "Premier League", "Premier", "#A66BFF", true),
            new Competition("esp.copa_del_rey", "Copa del Rey", "Copa", "#F5B942", true),
            new Competition("uefa.champions", "Champions League", "UCL", "#4C8DFF", true),
            new Competition("ita.1", "Serie A", "Serie A", "#2FC4B2", false),
            new Competition("ger.1", "Bundesliga", "Bundes", "#E8486B", false),
            new Competition("fra.1", "Ligue 1", "Ligue 1", "#9BD64A", false),
            new Competition("uefa.europa", "Europa League", "UEL", "#FF8A3D", false)
        };
    }

    class Team
    {
        public string Name;
        public string Logo;
        public string Score;
    }

    class Match
    {
        public Competition Competition;
        public DateTime Kickoff;   // local time
        public bool Live;
        public bool Finished;
        public bool TimeUnknown;
        public string Clock;
        public string Round;
        public Team Home;
        public Team Away;
    }

    static class Feed
    {
        const string Url = "https://site.api.espn.com/apis/site/v2/sports/soccer/{0}/scoreboard?dates={1}&limit=300";

        public static List<Match> Load(Competition competition, DateTime month)
        {
            var request = (HttpWebRequest)WebRequest.Create(
                string.Format(Url, competition.Id, month.ToString("yyyyMM", CultureInfo.InvariantCulture)));
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            request.Timeout = 20000;
            using (var response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                return Parse(competition, reader.ReadToEnd());
            }
        }

        static List<Match> Parse(Competition competition, string json)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = serializer.Deserialize<Dictionary<string, object>>(json);
            var matches = new List<Match>();
            foreach (var ev in Items(root, "events"))
            {
                var contest = Items(ev, "competitions").FirstOrDefault();
                var type = Child(Child(ev, "status"), "type");
                DateTime utc;
                if (contest == null || type == null || !DateTime.TryParse(Text(ev, "date"), CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out utc))
                    continue;

                var state = Text(type, "state");
                var match = new Match
                {
                    Competition = competition,
                    Kickoff = utc.ToLocalTime(),
                    Live = state == "in",
                    Finished = state == "post",
                    TimeUnknown = Text(type, "shortDetail") == "TBD" || Text(type, "detail") == "TBD",
                    Clock = Text(type, "shortDetail"),
                    Round = RoundName(Text(Child(ev, "season"), "slug"))
                };
                foreach (var side in Items(contest, "competitors"))
                {
                    var info = Child(side, "team");
                    var team = new Team
                    {
                        Name = Text(info, "shortDisplayName"),
                        Logo = Text(info, "logo"),
                        Score = Text(side, "score")
                    };
                    if (Text(side, "homeAway") == "home") match.Home = team; else match.Away = team;
                }
                if (match.Home != null && match.Away != null) matches.Add(match);
            }
            return matches;
        }

        // Cup slugs look like "round-of-16"; league slugs carry the season year and are not worth showing.
        static string RoundName(string slug)
        {
            if (string.IsNullOrEmpty(slug) || char.IsDigit(slug[0])) return "";
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(slug.Replace('-', ' ')).Replace(" Of ", " of ");
        }

        static Dictionary<string, object> Child(Dictionary<string, object> node, string key)
        {
            object value;
            return node != null && node.TryGetValue(key, out value) ? value as Dictionary<string, object> : null;
        }

        static IEnumerable<Dictionary<string, object>> Items(Dictionary<string, object> node, string key)
        {
            object value;
            var list = node != null && node.TryGetValue(key, out value) ? value as System.Collections.IEnumerable : null;
            return list == null ? Enumerable.Empty<Dictionary<string, object>>() : list.OfType<Dictionary<string, object>>();
        }

        static string Text(Dictionary<string, object> node, string key)
        {
            object value;
            return node != null && node.TryGetValue(key, out value) && value != null ? value.ToString() : "";
        }
    }

    class Settings
    {
        public double Left = double.NaN;
        public double Top = double.NaN;
        public double Width = 340;
        public double Height = 560;
        public bool Pinned;
        public string Filter = "";
        public List<string> Enabled = Competition.All.Where(c => c.OnByDefault).Select(c => c.Id).ToList();

        static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FootballWidget");
        static readonly string FilePath = Path.Combine(Folder, "settings.txt");

        public static void Delete()
        {
            try
            {
                File.Delete(FilePath);
                Directory.Delete(Folder);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static Settings Load()
        {
            var settings = new Settings();
            try
            {
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var parts = line.Split(new[] { '=' }, 2);
                    if (parts.Length != 2) continue;
                    double number;
                    bool parsed = double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out number);
                    if (parts[0] == "left" && parsed) settings.Left = number;
                    if (parts[0] == "top" && parsed) settings.Top = number;
                    if (parts[0] == "width" && parsed) settings.Width = number;
                    if (parts[0] == "height" && parsed) settings.Height = number;
                    if (parts[0] == "pinned") settings.Pinned = parts[1] == "True";
                    if (parts[0] == "filter") settings.Filter = parts[1];
                    if (parts[0] == "enabled") settings.Enabled = parts[1].Split(',').Where(s => s.Length > 0).ToList();
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return settings;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllLines(FilePath, new[]
                {
                    "left=" + Left.ToString(CultureInfo.InvariantCulture),
                    "top=" + Top.ToString(CultureInfo.InvariantCulture),
                    "width=" + Width.ToString(CultureInfo.InvariantCulture),
                    "height=" + Height.ToString(CultureInfo.InvariantCulture),
                    "pinned=" + Pinned,
                    "filter=" + Filter,
                    "enabled=" + string.Join(",", Enabled)
                });
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // The downloaded file is its own installer: per-user, no admin rights.
    static class Installer
    {
        static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\FootballWidget");
        public static readonly string Target = Path.Combine(Folder, "FootballWidget.exe");
        static readonly string Shortcut = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Football Widget.lnk");

        static string Current { get { return Assembly.GetExecutingAssembly().Location; } }

        public static bool RunningInstalled
        {
            get { return string.Equals(Current, Target, StringComparison.OrdinalIgnoreCase); }
        }

        public static bool StartsWithWindows
        {
            get { return File.Exists(Shortcut); }
            set
            {
                if (!value)
                {
                    File.Delete(Shortcut);
                    return;
                }
                var shellType = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(shellType);
                object link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { Shortcut });
                var linkType = link.GetType();
                linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { Target });
                linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Folder });
                linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            }
        }

        public static void Install()
        {
            StopInstalledCopy();
            Directory.CreateDirectory(Folder);
            File.Copy(Current, Target, true);
            StartsWithWindows = true;
            System.Diagnostics.Process.Start(Target);
        }

        // Call just before exiting: a program cannot delete its own file while it is running.
        public static void Uninstall()
        {
            StopInstalledCopy();
            StartsWithWindows = false;
            Settings.Delete();
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe",
                "/c ping 127.0.0.1 -n 3 >nul & del \"" + Target + "\" & rmdir \"" + Folder + "\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WorkingDirectory = Path.GetTempPath()
            });
        }

        static void StopInstalledCopy()
        {
            foreach (var process in System.Diagnostics.Process.GetProcessesByName("FootballWidget"))
            {
                try
                {
                    if (process.Id == System.Diagnostics.Process.GetCurrentProcess().Id) continue;
                    if (!string.Equals(process.MainModule.FileName, Target, StringComparison.OrdinalIgnoreCase)) continue;
                    process.Kill();
                    process.WaitForExit(5000);
                }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { } // already gone
            }
        }
    }

    class Widget : Window
    {
        const string Layout = @"
<Border xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        CornerRadius='14' Background='#F2151922' BorderBrush='#33FFFFFF' BorderThickness='1'>
  <Border.Resources>
    <Style TargetType='ScrollBar'>
      <Setter Property='Width' Value='5'/>
      <Setter Property='MinWidth' Value='5'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ScrollBar'>
            <Track x:Name='PART_Track' IsDirectionReversed='True'>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType='Thumb'>
                      <Border Background='#40FFFFFF' CornerRadius='2.5'/>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType='Button'>
      <Setter Property='Foreground' Value='#C9D1E0'/>
      <Setter Property='Background' Value='Transparent'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='FontSize' Value='11.5'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='bg' Background='{TemplateBinding Background}' CornerRadius='9' Padding='8,3'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='bg' Property='Opacity' Value='0.75'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Border.Resources>
  <Grid>
  <Path Data='M 9,0 L 0,9 M 9,4.5 L 4.5,9' Stroke='#66FFFFFF' StrokeThickness='1' IsHitTestVisible='False'
        HorizontalAlignment='Right' VerticalAlignment='Bottom' Margin='0,0,4,4'/>
  <DockPanel Margin='12,10,8,8'>
    <DockPanel DockPanel.Dock='Top' x:Name='Header' Background='Transparent'>
      <Button x:Name='CloseButton' DockPanel.Dock='Right' Content='&#x2715;' ToolTip='Close'/>
      <Button x:Name='RefreshButton' DockPanel.Dock='Right' Content='&#x21BB;' FontSize='14' ToolTip='Refresh now'/>
      <TextBlock Text='Fixtures' Foreground='White' FontSize='17' FontWeight='SemiBold' VerticalAlignment='Center'/>
    </DockPanel>
    <WrapPanel DockPanel.Dock='Top' x:Name='Chips' Margin='0,8,0,4'/>
    <TextBlock DockPanel.Dock='Bottom' x:Name='Status' Foreground='#7C879C' FontSize='10.5' Margin='0,6,14,0'
               TextTrimming='CharacterEllipsis'/>
    <ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'>
      <StackPanel x:Name='List' Margin='0,0,4,0'/>
    </ScrollViewer>
  </DockPanel>
  </Grid>
</Border>";

        const int MaxRows = 80;
        const int MonthsAhead = 3;
        const double ColumnWidth = 270; // a second column of matches appears once two of these fit

        readonly Settings settings = Settings.Load();
        readonly Dictionary<string, List<Match>> cache = new Dictionary<string, List<Match>>();
        readonly Dictionary<string, ImageSource> logos = new Dictionary<string, ImageSource>();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        readonly StackPanel list;
        readonly WrapPanel chips;
        readonly TextBlock status;
        readonly string snapshotPath;
        DateTime lastFullLoad = DateTime.MinValue;
        DateTime lastSuccess = DateTime.MinValue;
        int failures;
        bool loading;
        bool reloadRequested;
        int columns = 1;
        bool uninstalling;

        public Widget(string snapshotPath, Size? snapshotSize)
        {
            this.snapshotPath = snapshotPath;
            Title = "Football Fixtures";
            MinWidth = 260;
            MinHeight = 240;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanResize;
            ShowActivated = false;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;

            var root = (Border)XamlReader.Parse(Layout);
            Content = root;
            list = (StackPanel)root.FindName("List");
            chips = (WrapPanel)root.FindName("Chips");
            status = (TextBlock)root.FindName("Status");
            ((Button)root.FindName("CloseButton")).Click += delegate { Close(); };
            ((Button)root.FindName("RefreshButton")).Click += delegate { Reload(true); };
            ((FrameworkElement)root.FindName("Header")).MouseLeftButtonDown += delegate { DragMove(); };
            list.SizeChanged += delegate
            {
                int fit = Math.Max(1, (int)(list.ActualWidth / ColumnWidth));
                if (fit == columns) return;
                columns = fit;
                Render();
            };

            PlaceOnScreen();
            if (snapshotSize != null)
            {
                Width = snapshotSize.Value.Width;
                Height = snapshotSize.Value.Height;
            }
            Topmost = settings.Pinned;
            ContextMenu = BuildMenu();
            RenderChips();
            status.Text = "Loading fixtures...";

            timer.Tick += delegate { OnTick(); };
            Loaded += delegate { Reload(true); timer.Start(); };
        }

        void PlaceOnScreen()
        {
            var area = SystemParameters.WorkArea;
            Width = Math.Max(MinWidth, Math.Min(settings.Width, SystemParameters.VirtualScreenWidth));
            Height = Math.Max(MinHeight, Math.Min(settings.Height, SystemParameters.VirtualScreenHeight - 32));
            bool visible = !double.IsNaN(settings.Left) && !double.IsNaN(settings.Top)
                && settings.Left > SystemParameters.VirtualScreenLeft - Width + 60
                && settings.Left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 60
                && settings.Top >= SystemParameters.VirtualScreenTop
                && settings.Top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 60;
            Left = visible ? settings.Left : area.Right - Width - 16;
            Top = visible ? settings.Top : area.Top + 16;
        }

        void Save()
        {
            if (snapshotPath == null && !uninstalling) settings.Save();
        }

        ContextMenu BuildMenu()
        {
            var menu = new ContextMenu();
            var pin = new MenuItem { Header = "Always on top", IsCheckable = true, IsChecked = settings.Pinned };
            pin.Click += delegate
            {
                settings.Pinned = pin.IsChecked;
                Topmost = settings.Pinned;
                if (!settings.Pinned) SendToBottom();
                Save();
            };
            menu.Items.Add(pin);

            var competitions = new MenuItem { Header = "Competitions" };
            foreach (var competition in Competition.All)
            {
                var c = competition;
                var item = new MenuItem
                {
                    Header = c.Name,
                    IsCheckable = true,
                    IsChecked = settings.Enabled.Contains(c.Id),
                    StaysOpenOnClick = true
                };
                item.Click += delegate
                {
                    if (item.IsChecked) settings.Enabled.Add(c.Id); else settings.Enabled.Remove(c.Id);
                    if (!settings.Enabled.Contains(settings.Filter)) settings.Filter = "";
                    Save();
                    RenderChips();
                    Render();
                    Reload(true);
                };
                competitions.Items.Add(item);
            }
            menu.Items.Add(competitions);

            var refresh = new MenuItem { Header = "Refresh" };
            refresh.Click += delegate { Reload(true); };
            menu.Items.Add(refresh);
            if (Installer.RunningInstalled)
            {
                menu.Items.Add(new Separator());
                var startup = new MenuItem { Header = "Start with Windows", IsCheckable = true, IsChecked = Installer.StartsWithWindows };
                startup.Click += delegate { Installer.StartsWithWindows = startup.IsChecked; };
                menu.Items.Add(startup);

                var uninstall = new MenuItem { Header = "Uninstall..." };
                uninstall.Click += delegate
                {
                    if (MessageBox.Show("Remove Football Widget from this PC?", "Football Widget",
                            MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                    Installer.Uninstall();
                    uninstalling = true;
                    Close();
                };
                menu.Items.Add(uninstall);
                menu.Items.Add(new Separator());
            }
            var exit = new MenuItem { Header = "Exit" };
            exit.Click += delegate { Close(); };
            menu.Items.Add(exit);
            return menu;
        }

        // ---- data -------------------------------------------------------

        void OnTick()
        {
            var now = DateTime.Now;
            bool matchOn = Visible().Any(m => m.Live || (!m.TimeUnknown && m.Kickoff <= now && m.Kickoff > now.AddHours(-3)));
            if (now - lastFullLoad >= TimeSpan.FromMinutes(failures > 0 ? 2 : 20)) Reload(true);
            else if (matchOn) Reload(false);
            else Render(); // keeps "Today" / "Tomorrow" correct across midnight
        }

        // full = every month in range; otherwise only the current month, for live scores.
        async void Reload(bool full)
        {
            if (loading)
            {
                if (full) reloadRequested = true;
                return;
            }
            loading = true;
            status.Text = "Updating...";

            var today = DateTime.Today;
            var first = new DateTime(today.Year, today.Month, 1);
            var jobs = (from competition in Competition.All.Where(c => settings.Enabled.Contains(c.Id))
                        from offset in Enumerable.Range(0, full ? MonthsAhead : 1)
                        let month = first.AddMonths(offset)
                        select new
                        {
                            Key = competition.Id + "|" + month.ToString("yyyyMM", CultureInfo.InvariantCulture),
                            Task = Task.Run(() => Feed.Load(competition, month))
                        }).ToList();

            int failed = 0;
            foreach (var job in jobs)
            {
                try { cache[job.Key] = await job.Task; }
                catch (Exception error)
                {
                    failed++; // keep whatever was cached for this competition and month
                    System.Diagnostics.Trace.WriteLine(job.Key + ": " + error.Message);
                }
            }

            failures = failed;
            if (failed < jobs.Count) lastSuccess = DateTime.Now;
            if (full) lastFullLoad = DateTime.Now;
            loading = false;
            Render();

            if (reloadRequested)
            {
                reloadRequested = false;
                Reload(true);
            }
            else if (snapshotPath != null) TakeSnapshot();
        }

        IEnumerable<Match> Visible()
        {
            var cutoff = DateTime.Now.AddHours(-3);
            return cache.Values.SelectMany(m => m)
                .Where(m => settings.Enabled.Contains(m.Competition.Id))
                .Where(m => settings.Filter.Length == 0 || m.Competition.Id == settings.Filter)
                .Where(m => !m.Finished && (m.Live || m.Kickoff > cutoff || (m.TimeUnknown && m.Kickoff.Date >= DateTime.Today)))
                .OrderByDescending(m => m.Live)
                .ThenBy(m => m.Kickoff);
        }

        // ---- view -------------------------------------------------------

        void RenderChips()
        {
            chips.Children.Clear();
            AddChip("", "All", "#FFFFFF");
            foreach (var c in Competition.All.Where(c => settings.Enabled.Contains(c.Id)))
                AddChip(c.Id, c.Short, c.Color);
        }

        void AddChip(string id, string text, string color)
        {
            bool selected = settings.Filter == id;
            var chip = new Button
            {
                Content = text,
                Margin = new Thickness(0, 0, 5, 5),
                Background = selected ? Paint(color) : Paint("#1FFFFFFF")
            };
            if (selected) chip.Foreground = Paint("#10131A");
            chip.Click += delegate
            {
                settings.Filter = id;
                Save();
                RenderChips();
                Render();
            };
            chips.Children.Add(chip);
        }

        void Render()
        {
            list.Children.Clear();
            var matches = Visible().Take(MaxRows).ToList();
            string day = null;
            System.Windows.Controls.Primitives.UniformGrid group = null;
            foreach (var match in matches)
            {
                var label = match.Live ? "LIVE NOW" : DayLabel(match.Kickoff);
                if (label != day)
                {
                    day = label;
                    list.Children.Add(Label(label.ToUpperInvariant(), 10.5, match.Live ? "#FF5A5F" : "#8A95AB",
                        FontWeights.Bold, new Thickness(2, 8, 0, 4)));
                    group = new System.Windows.Controls.Primitives.UniformGrid { Columns = columns };
                    list.Children.Add(group);
                }
                group.Children.Add(Row(match));
            }

            if (matches.Count == 0 && !loading)
            {
                var empty = settings.Enabled.Count == 0 ? "No competitions selected. Right-click to choose."
                    : failures > 0 ? "Could not reach the fixtures service. Retrying shortly."
                    : "No upcoming matches published yet.";
                var text = Label(empty, 12, "#8A95AB", FontWeights.Normal, new Thickness(2, 20, 2, 0));
                text.TextWrapping = TextWrapping.Wrap;
                list.Children.Add(text);
            }

            if (loading) return;
            var updated = lastSuccess == DateTime.MinValue ? "never" : lastSuccess.ToString("HH:mm");
            status.Text = failures > 0
                ? "Some data failed to load. Last update " + updated
                : "Updated " + updated + "  \u00B7  times in your local zone";
        }

        static string DayLabel(DateTime when)
        {
            if (when.Date == DateTime.Today) return "Today";
            if (when.Date == DateTime.Today.AddDays(1)) return "Tomorrow";
            return when.ToString("ddd d MMM", CultureInfo.InvariantCulture);
        }

        FrameworkElement Row(Match match)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            grid.Children.Add(new Border { Background = Paint(match.Competition.Color), CornerRadius = new CornerRadius(2) });

            var time = match.Live ? match.Clock : match.TimeUnknown ? "TBC" : match.Kickoff.ToString("HH:mm");
            var timeText = Label(time, 12.5, match.Live ? "#FF5A5F" : "#E8ECF5", FontWeights.SemiBold, new Thickness(0));
            timeText.HorizontalAlignment = HorizontalAlignment.Center;
            timeText.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(timeText, 1);
            grid.Children.Add(timeText);

            var teams = new StackPanel();
            teams.Children.Add(TeamLine(match.Home));
            teams.Children.Add(TeamLine(match.Away));
            Grid.SetColumn(teams, 2);
            grid.Children.Add(teams);

            if (match.Live)
            {
                var score = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 2, 0) };
                score.Children.Add(Label(match.Home.Score, 13, "#FFFFFF", FontWeights.Bold, new Thickness(0, 1, 0, 1)));
                score.Children.Add(Label(match.Away.Score, 13, "#FFFFFF", FontWeights.Bold, new Thickness(0, 1, 0, 1)));
                Grid.SetColumn(score, 3);
                grid.Children.Add(score);
            }

            var tip = match.Competition.Name + (match.Round.Length > 0 ? " \u00B7 " + match.Round : "");
            return new Border
            {
                Child = grid,
                Background = Paint("#14FFFFFF"),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6, 5, 6, 5),
                Margin = new Thickness(0, 0, columns > 1 ? 4 : 0, 4),
                ToolTip = tip
            };
        }

        FrameworkElement TeamLine(Team team)
        {
            var line = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var badge = new Image { Width = 16, Height = 16, Margin = new Thickness(0, 0, 7, 0), Source = Logo(team.Logo) };
            var holder = new Border { Child = badge };
            line.Children.Add(holder);
            var name = Label(team.Name, 12.5, "#E8ECF5", FontWeights.Normal, new Thickness(0));
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            line.Children.Add(name);
            return line;
        }

        ImageSource Logo(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            ImageSource image;
            if (logos.TryGetValue(url, out image)) return image;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            // ESPN's "-dark" crests are drawn for dark backgrounds (some navy crests vanish otherwise).
            bitmap.UriSource = new Uri(url.Replace("/teamlogos/soccer/500/", "/teamlogos/soccer/500-dark/"));
            bitmap.DecodePixelWidth = 48;
            bitmap.EndInit();
            // Not every club has a dark variant: fall back to the standard crest.
            bitmap.DownloadFailed += delegate
            {
                var standard = new BitmapImage(new Uri(url));
                logos[url] = standard;
                standard.DownloadCompleted += delegate { Render(); };
            };
            logos[url] = bitmap;
            return bitmap;
        }

        static TextBlock Label(string text, double size, string color, FontWeight weight, Thickness margin)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = Paint(color), FontWeight = weight, Margin = margin };
        }

        static Brush Paint(string color)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }

        // ---- desktop behaviour -----------------------------------------

        [StructLayout(LayoutKind.Sequential)]
        struct WindowPos
        {
            public IntPtr Hwnd, InsertAfter;
            public int X, Y, Cx, Cy;
            public uint Flags;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindow(string className, string windowName);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var handle = new WindowInteropHelper(this).Handle;
            const int style = -16, exStyle = -20, owner = -8;
            const long maximizeBox = 0x10000;
            SetWindowLongPtr(handle, style, new IntPtr(GetWindowLongPtr(handle, style).ToInt64() & ~maximizeBox));
            const long toolWindow = 0x80; // hides it from the taskbar and Alt+Tab (0x40000 = app window, cleared)
            SetWindowLongPtr(handle, exStyle, new IntPtr((GetWindowLongPtr(handle, exStyle).ToInt64() | toolWindow) & ~0x40000L));
            var desktop = FindWindow("Progman", null);
            if (desktop != IntPtr.Zero) SetWindowLongPtr(handle, owner, desktop); // survive Win+D
            HwndSource.FromHwnd(handle).AddHook(Hook);
            if (!settings.Pinned) SendToBottom();
        }

        void SendToBottom()
        {
            const uint noSize = 0x1, noMove = 0x2, noActivate = 0x10;
            SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(1), 0, 0, 0, 0, noSize | noMove | noActivate);
        }

        // The window has no frame, so report which edge or corner the mouse is on and let Windows resize.
        int HitTest(IntPtr lParam)
        {
            const double edge = 6, corner = 14;
            long packed = lParam.ToInt64();
            var p = PointFromScreen(new Point((short)(packed & 0xFFFF), (short)((packed >> 16) & 0xFFFF)));
            double right = ActualWidth - p.X, bottom = ActualHeight - p.Y;

            if (right < corner && bottom < corner) return 17; // HTBOTTOMRIGHT
            if (p.X < corner && bottom < corner) return 16;   // HTBOTTOMLEFT
            if (p.X < edge) return p.Y < corner ? 13 : 10;    // HTTOPLEFT : HTLEFT
            if (right < edge) return p.Y < corner ? 14 : 11;  // HTTOPRIGHT : HTRIGHT
            if (p.Y < edge) return 12;                        // HTTOP
            if (bottom < edge) return 15;                     // HTBOTTOM
            return 0;
        }

        // Unless pinned, stay behind normal windows even when clicked.
        IntPtr Hook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int windowPosChanging = 0x46, hitTest = 0x84, exitSizeMove = 0x232;
            const uint noZOrder = 0x4;
            if (message == hitTest)
            {
                int edge = HitTest(lParam);
                if (edge != 0)
                {
                    handled = true;
                    return new IntPtr(edge);
                }
            }
            if (message == exitSizeMove)
            {
                settings.Left = Left;
                settings.Top = Top;
                settings.Width = ActualWidth;
                settings.Height = ActualHeight;
                Save();
            }
            if (message == windowPosChanging && !settings.Pinned)
            {
                var position = (WindowPos)Marshal.PtrToStructure(lParam, typeof(WindowPos));
                if ((position.Flags & noZOrder) == 0)
                {
                    position.InsertAfter = new IntPtr(1);
                    Marshal.StructureToPtr(position, lParam, false);
                }
            }
            return IntPtr.Zero;
        }

        // ---- self-check -------------------------------------------------

        // "--snapshot file.png" renders the widget to an image and exits; used to verify a build.
        void TakeSnapshot()
        {
            var wait = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; // let crests download
            wait.Tick += delegate
            {
                wait.Stop();
                var root = (FrameworkElement)Content;
                var bitmap = new RenderTargetBitmap((int)root.ActualWidth * 2, (int)root.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32);
                bitmap.Render(root);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var stream = File.Create(snapshotPath)) encoder.Save(stream);

                var report = new StringBuilder();
                report.AppendLine("failures=" + failures);
                foreach (var group in Visible().GroupBy(m => m.Competition.Name))
                    report.AppendLine(group.Key + "=" + group.Count() + " next=" + group.Min(m => m.Kickoff).ToString("yyyy-MM-dd HH:mm"));
                File.WriteAllText(snapshotPath + ".txt", report.ToString());
                Close();
            };
            wait.Start();
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
            ServicePointManager.DefaultConnectionLimit = 8;
            // --snapshot file.png [width height]
            var snapshot = args.Length >= 2 && args[0] == "--snapshot" ? Path.GetFullPath(args[1]) : null;
            Size? size = null;
            if (snapshot != null && args.Length == 4)
                size = new Size(double.Parse(args[2], CultureInfo.InvariantCulture), double.Parse(args[3], CultureInfo.InvariantCulture));

            if (args.Length == 1 && args[0] == "--install") { Installer.Install(); return; }
            if (args.Length == 1 && args[0] == "--uninstall") { Installer.Uninstall(); return; }

            // Opened from Downloads (or anywhere else): offer to install.
            if (snapshot == null && !Installer.RunningInstalled)
            {
                var verb = File.Exists(Installer.Target) ? "Update" : "Install";
                var answer = MessageBox.Show(
                    verb + " Football Widget?\n\nIt will sit on your desktop and start with Windows. No admin rights needed.\n\n" +
                    "Yes: " + verb.ToLowerInvariant() + "\nNo: just try it once, without installing",
                    "Football Widget", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (answer == MessageBoxResult.Cancel) return;
                if (answer == MessageBoxResult.Yes)
                {
                    try { Installer.Install(); }
                    catch (Exception error)
                    {
                        MessageBox.Show("Could not install: " + error.Message, "Football Widget",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    return;
                }
            }

            bool first;
            using (var mutex = new Mutex(true, "FootballWidget.SingleInstance", out first))
            {
                if (!first && snapshot == null) return;
                new Application().Run(new Widget(snapshot, size));
            }
        }
    }
}
