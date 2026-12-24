using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PocketDeck
{
    internal sealed partial class App
    {
        // Synthetic UI renders for documentation and CI. Never connect to a live SDK.
        void Preview(string dir)
        {
            if (!demo) throw new InvalidOperationException();
            Directory.CreateDirectory(dir);
            var grid = (Grid)window.Content;
            grid.Background = window.Background;
            Action<string> save = name => {
                grid.Measure(new Size(1080, 704));
                grid.Arrange(new Rect(0, 0, 1080, 704));
                grid.UpdateLayout();
                var frame = new RenderTargetBitmap(1080, 704, 96, 96, PixelFormats.Pbgra32);
                frame.Render(grid);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(frame));
                using (var dest = File.Create(Path.Combine(dir, name + ".png"))) png.Save(dest);
            };
            save("devices");
            var selected = Selected();
            cancel = new CancellationTokenSource();
            SetBusy(true);
            int step = 0;
            var names = new[] { "running", "second", "third" };
            android = new Android(new Sample(), Record, (p,state) => {
                State(p, state);
                if (state == "Installing") save(names[step++]);
            });
            var batch = new Batch(android);
            string summary = batch.Run(selected, Sample.Apk, cancel.Token);
            if (batch.Installed != 3) throw new InvalidOperationException(summary);
            Record(summary);
            ShowDevices(android.Discover(), selected.Select(p => p.Label).ToArray());
            cancel.Dispose();
            cancel = null;
            SetBusy(false);
            Message(summary);
            save("result");
            Page("Activity");
            save("activity");
            Page("Setup");
            save("setup");
        }
    }
}
