using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace WaifuTron.HOME
{
    // Smooth mouse-parallax driver.
    //
    // It watches where the mouse is inside a host control (usually the form) and turns that
    // into a value from -1 to 1 on each axis (0,0 = mouse in the middle). That value is
    // eased toward the mouse every frame, so layers glide instead of jumping.
    //
    // Usage:
    //   var parallax = new ParallaxController(this);
    //   parallax.AddLayer(o => someControl.Parallax = o, 1f);   // o.X / o.Y are -1..1
    //   parallax.Start();
    //   ... parallax.Dispose();  when the form closes
    public sealed class ParallaxController : IDisposable
    {
        private sealed class Layer
        {
            public Action<PointF> Apply = null!;
            public float Depth;
        }

        private readonly Control host;
        private readonly System.Windows.Forms.Timer timer;
        private readonly Stopwatch clock = new Stopwatch();
        private readonly List<Layer> layers = new List<Layer>();

        private PointF current;       // smoothed value that layers actually receive
        private PointF target;        // where the mouse currently is (-1..1)
        private PointF lastApplied = new PointF(float.NaN, float.NaN);
        private double lastTime;

        // How quickly layers follow the mouse. Lower = floatier/slower, higher = snappier.
        public float Smoothness { get; set; } = 5f;

        public ParallaxController(Control host)
        {
            this.host = host;
            timer = new System.Windows.Forms.Timer { Interval = 15 };   // ~60 updates per second
            timer.Tick += (s, e) => Update();
        }

        // depth scales how strongly this layer reacts (1 = full, 0.5 = half, negative = opposite way)
        public void AddLayer(Action<PointF> apply, float depth = 1f)
        {
            layers.Add(new Layer { Apply = apply, Depth = depth });
        }

        public void Start()
        {
            lastTime = 0;
            clock.Restart();
            timer.Start();
        }

        public void Stop()
        {
            timer.Stop();
            clock.Stop();
        }

        private void Update()
        {
            if (host.IsDisposed || layers.Count == 0) return;

            // Frame-rate independent easing
            double now = clock.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(now - lastTime, 0.05);
            lastTime = now;

            // Mouse position relative to the middle of the host, -1..1
            Point p = host.PointToClient(Cursor.Position);
            Rectangle r = host.ClientRectangle;
            if (r.Width > 0 && r.Height > 0 && r.Contains(p))
            {
                target = new PointF(
                    (p.X - r.Width / 2f) / (r.Width / 2f),
                    (p.Y - r.Height / 2f) / (r.Height / 2f));
            }
            else
            {
                target = PointF.Empty;   // mouse left the window: glide back to center
            }

            // Exponential smoothing toward the target
            float k = 1f - (float)Math.Exp(-Smoothness * dt);
            current = new PointF(
                current.X + (target.X - current.X) * k,
                current.Y + (target.Y - current.Y) * k);

            // Snap when it is basically there so we stop redrawing
            if (Math.Abs(target.X - current.X) < 0.0005f) current.X = target.X;
            if (Math.Abs(target.Y - current.Y) < 0.0005f) current.Y = target.Y;

            if (current == lastApplied) return;   // nothing moved, skip redraw
            lastApplied = current;

            foreach (var layer in layers)
                layer.Apply(new PointF(current.X * layer.Depth, current.Y * layer.Depth));
        }

        public void Dispose()
        {
            timer.Stop();
            timer.Dispose();
        }
    }
}