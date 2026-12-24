using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

[assembly: AssemblyTitle("PocketDeck for Windows")]
[assembly: AssemblyDescription("Android virtual device manager for testing APKs")]
[assembly: AssemblyVersion("0.1.0.0")]

namespace PocketDeck
{
    internal sealed partial class App
    {
        readonly Window window = Load<Window>("Main.xaml");
        readonly Dictionary<Phone, Border> rows = new Dictionary<Phone, Border>();
        readonly string[] tabs = { "Devices", "Activity", "Setup" };
        readonly string[] tiles = { "#E0F5EF", "#E5EDFF", "#F2E9FF", "#FFF0DE", "#FCE6F0" };
        readonly string[] inks = { "#087E70", "#436FCE", "#8452C3", "#B16B19", "#BC5484" };
        Android android;
        Phone[] devices = new Phone[0];
        bool demo, busy, marking;
        CancellationTokenSource cancel;
        string apk;

        [STAThread]
        public static int Main(string[] args)
        {
            bool preview = args.Length == 2 && args[0] == "--preview";
            bool fresh;
            using (var mutex = new Mutex(true, preview ? null : @"Local\PocketDeck-AVD-Preview", out fresh))
            {
                try
                {
                    if (!fresh) { MessageBox.Show("PocketDeck is already open.", "PocketDeck"); return 0; }
                    var host = new Application();
                    var app = new App();
                    if (preview) { app.Preview(args[1]); return 0; }
                    return host.Run(app.window);
                }
                catch (Exception e)
                {
                    if (preview) Console.Error.WriteLine(e);
                    else MessageBox.Show(e.GetBaseException().Message, "PocketDeck", MessageBoxButton.OK, MessageBoxImage.Error);
                    return 1;
                }
            }
        }

        static T Load<T>(string resource)
        {
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
                return (T)XamlReader.Load(input);
        }
        T Get<T>(string name) where T : class { return (T)window.FindName(name); }
        T Cell<T>(Phone p, string name) where T : class { return (T)rows[p].FindName(name); }
        static Brush Ink(string code) { return (Brush)new BrushConverter().ConvertFromString(code); }
        void Ui(Action action)
        {
            if (window.Dispatcher.CheckAccess()) action();
            else window.Dispatcher.Invoke(action);
        }
        void Record(string text)
        {
            Ui(() => {
                var h = Get<TextBox>("History");
                h.AppendText((demo ? "DEMO" : DateTime.Now.ToString("HH:mm:ss")) + "    " + text + "\r\n");
                h.ScrollToEnd();
            });
        }
        void Message(string text)
        {
            var box = Get<TextBlock>("Message");
            box.Text = text;
            box.ToolTip = text;
        }

        App()
        {
            foreach (string tab in tabs) Get<Button>(tab + "Nav").Click += (s, e) => Page(tab);
            Get<Button>("Switch").Click += (s, e) => Page("Setup");
            Get<Button>("Demo").Click += (s, e) => Demo();
            Get<Button>("Refresh").Click += (s, e) => Run(() => "Device list refreshed.");
            Get<Button>("Cancel").Click += (s, e) => {
                if (cancel != null) { cancel.Cancel(); Message("Stopping after the current device."); }
            };
            Get<Button>("Install").Click += (s, e) => Install();
            Get<Button>("Choose").Click += (s, e) => Choose();
            Get<CheckBox>("All").Click += (s, e) => {
                marking = true;
                foreach (var p in devices) Cell<CheckBox>(p, "Select").IsChecked = Get<CheckBox>("All").IsChecked == true;
                marking = false;
                Selection();
            };
            Get<Button>("Browse").Click += (s, e) => {
                using (var picker = new System.Windows.Forms.FolderBrowserDialog())
                {
                    picker.Description = "Select the root of your trusted Android SDK";
                    picker.ShowNewFolderButton = false;
                    if (picker.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        Get<TextBox>("Folder").Text = picker.SelectedPath;
                }
            };
            Get<Hyperlink>("Terms").Click += (s, e) => {
                try { Process.Start(new ProcessStartInfo("https://developer.android.com/studio/terms") { UseShellExecute = true }); }
                catch (Exception ex) { Message(ex.Message); }
            };
            Get<TextBox>("Folder").TextChanged += (s, e) => Get<CheckBox>("Consent").IsChecked = false;
            Get<Button>("Connect").Click += (s, e) => Connect();
            window.Closing += (s, e) => {
                if (busy) { e.Cancel = true; Message("Wait for the operation to finish before closing."); }
            };
            Demo();
        }

        void Page(string name)
        {
            foreach (string tab in tabs)
            {
                var current = tab == name;
                Get<FrameworkElement>(tab).Visibility = current ? Visibility.Visible : Visibility.Collapsed;
                Get<Button>(tab + "Nav").Background = Ink(current ? "#25425A" : "Transparent");
                Get<Button>(tab + "Nav").Foreground = Ink(current ? "#8CF2D9" : "#B9C6D9");
            }
            Get<TextBlock>("Heading").Text = name == "Devices" ? "Virtual devices" : name == "Setup" ? "SDK setup" : "Activity";
            Get<StackPanel>("Actions").Visibility = name == "Devices" ? Visibility.Visible : Visibility.Collapsed;
        }

        void Configure(Android backend, Phone[] initial, bool sample)
        {
            demo = sample;
            android = backend;
            apk = demo ? Sample.Apk : null;
            Get<TextBox>("History").Clear();
            Get<TextBlock>("Mode").Text = demo ? "DEMO MODE" : "LOCAL SDK";
            Get<TextBlock>("ModeCopy").Text = demo ? "Sample devices only. No SDK calls." : "Using your Android virtual devices.";
            Get<Button>("Switch").Content = demo ? "Connect SDK" : "SDK settings";
            Get<Button>("Choose").Content = demo ? "Reset demo" : "Choose APK";
            Get<TextBlock>("File").Text = apk ?? "Choose a standalone APK";
            Get<TextBlock>("SetupStatus").Text = "The SDK path and session history are kept in memory only.";
            ShowDevices(initial, demo ? initial.Take(3).Select(p => p.Label).ToArray() : new string[0]);
            Page("Devices");
            string message = demo ? "Try a simulated install on the three selected devices." :
                devices.Length == 0 ? "Create an AVD in Android Studio, then refresh." : "Connected. Choose a test APK and its target devices.";
            Message(message);
            Record(message);
        }
        void Demo()
        {
            var sample = new Android(new Sample(), Record, State);
            Configure(sample, sample.Discover(), true);
        }
        async void Connect()
        {
            var notice = Get<TextBlock>("SetupStatus");
            if (Get<CheckBox>("Consent").IsChecked != true)
            {
                notice.Text = "Confirm that you have accepted the SDK terms and trust this folder.";
                return;
            }
            SetBusy(true);
            try
            {
                string folder = Environment.ExpandEnvironmentVariables(Get<TextBox>("Folder").Text.Trim());
                var sdk = new Android(new LocalSdk(folder), Record, State);
                notice.Text = "Looking for virtual devices…";
                var found = await Task.Run(() => sdk.Discover());
                Configure(sdk, found, false);
            }
            catch (Exception ex) { notice.Text = ex.Message; Message("Connection failed. The previous session is unchanged."); }
            finally { SetBusy(false); }
        }

        void ShowDevices(Phone[] found, string[] selected)
        {
            marking = true;
            devices = found;
            rows.Clear();
            var list = Get<StackPanel>("Rows");
            list.Children.Clear();
            foreach (Phone p in found)
            {
                int index = rows.Count % tiles.Length;
                var row = Load<Border>("Row.xaml");
                rows[p] = row;
                list.Children.Add(row);
                Cell<Border>(p, "Tile").Background = Ink(tiles[index]);
                Cell<Border>(p, "PhoneIcon").BorderBrush = Ink(inks[index]);
                Cell<TextBlock>(p, "PhoneName").Text = p.Label;
                Cell<TextBlock>(p, "PhoneName").ToolTip = p.Label;
                var check = Cell<CheckBox>(p, "Select");
                AutomationProperties.SetName(check, "Select " + p.Label);
                check.IsChecked = selected.Contains(p.Label);
                check.Checked += (s, e) => Selection();
                check.Unchecked += (s, e) => Selection();
                Cell<Button>(p, "Power").Click += (s, e) => Power(p);
                State(p, p.Status);
            }
            marking = false;
            Selection();
        }
        Phone[] Selected() { return devices.Where(p => Cell<CheckBox>(p, "Select").IsChecked == true).ToArray(); }
        void Selection()
        {
            if (marking) return;
            int n = Selected().Length;
            Get<CheckBox>("All").IsChecked = n > 0 && n == devices.Length;
            Get<TextBlock>("Selection").Text = n + " of " + devices.Length + " devices selected";
            Get<TextBlock>("Detail").Text = n > 1 ? "One at a time. Devices already running stay open." :
                n == 1 ? "The selected emulator stays open after installation." : "Select one or more devices to test your build.";
            Get<Button>("Install").IsEnabled = !busy && n > 0;
        }

        void State(Phone p, string status)
        {
            Ui(() => {
                if (!rows.ContainsKey(p)) return;
                p.Status = status;
                if (busy && status == "Installing")
                    Message("Installing " + Path.GetFileName(apk) + " on " + p.Label + "…");
                bool ready = status == "Ready" || status == "Installed";
                bool off = status == "Stopped";
                string color = ready ? "#087869" : off ? "#667990" : "#9B5C06";
                Cell<TextBlock>(p, "State").Text = status;
                Cell<TextBlock>(p, "State").Foreground = Ink(color);
                Cell<System.Windows.Shapes.Ellipse>(p, "Lamp").Fill = Ink(off ? "#ACBACC" : color);
                Cell<TextBlock>(p, "Subtitle").Text = p.Serial ?? "Android virtual device";
                var btn = Cell<Button>(p, "Power");
                btn.Content = off ? "Start" : "Stop";
                btn.IsEnabled = ready || off;
                AutomationProperties.SetName(btn, (string)btn.Content + " " + p.Label);
            });
        }

        void SetBusy(bool on)
        {
            busy = on;
            foreach (string name in new[] { "Setup", "Switch", "Choose", "Refresh", "All", "Rows" })
                Get<FrameworkElement>(name).IsEnabled = !on;
            Get<Button>("Cancel").Visibility = on && cancel != null ? Visibility.Visible : Visibility.Collapsed;
            Selection();
        }
        async void Run(Func<string> task)
        {
            if (busy) return;
            string[] selection = Selected().Select(p => p.Label).ToArray();
            SetBusy(true);
            Message("Checking devices…");
            try
            {
                string result = await Task.Run(task);
                Message(result);
                Record(result);
            }
            catch (Exception ex) { Record(ex.Message); Message(ex.Message); }
            try { ShowDevices(await Task.Run(() => android.Discover()), selection); }
            catch (Exception ex) { Record(ex.Message); Message("Refresh failed. Check Activity. " + ex.Message); }
            finally
            {
                if (cancel != null) { cancel.Dispose(); cancel = null; }
                SetBusy(false);
            }
        }
        bool Confirm(string text)
        {
            return demo || MessageBox.Show(window, text, "PocketDeck", MessageBoxButton.OKCancel,
                MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;
        }
        void Power(Phone p)
        {
            bool start = p.Status == "Stopped";
            if (!start && !Confirm("Stop " + p.Label + "? Unsaved app state may be lost.")) return;
            Run(() => {
                if (start) android.Start(p); else android.Stop(p);
                return p.Label + (start ? " is ready." : " stopped.");
            });
        }
        bool Choose()
        {
            if (demo) { Demo(); return false; }
            var dlg = new OpenFileDialog { Filter = "Android package (*.apk)|*.apk", CheckFileExists = true };
            if (dlg.ShowDialog(window) != true) return false;
            apk = dlg.FileName;
            Get<TextBlock>("File").Text = Path.GetFileName(apk);
            return true;
        }
        void Install()
        {
            var selected = Selected();
            if (busy || selected.Length == 0 || (apk == null && !Choose())) return;
            if (!Confirm("Install or update this APK on the following test devices?\n\n" + apk +
                "\n\n" + String.Join("\n", selected.Select(p => p.Label)) +
                "\n\nUse trusted builds only. App updates may change test data.")) return;
            var batch = new Batch(android);
            cancel = new CancellationTokenSource();
            Run(() => batch.Run(selected, apk, cancel.Token));
        }
    }
}
