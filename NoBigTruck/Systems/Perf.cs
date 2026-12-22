// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System.Diagnostics;
using System.Text;

namespace NoBigTruck.Systems
{
    /// <summary>
    /// Development tool: what the mod costs. Only active with the option "Measure performance".
    /// Job systems are sampled every 64th run: the job is completed right away, so the time covers main
    /// thread and worker time (an upper limit, normally the worker part runs beside the game). Systems that
    /// work on the main thread are timed on every run. Main thread only, no locking.
    /// </summary>
    public sealed class Perf
    {
        public static readonly Perf Orders = new Perf("orders");
        public static readonly Perf Transfers = new Perf("warehouse transfers");
        public static readonly Perf Swap = new Perf("construction swap");
        public static readonly Perf Census = new Perf("truck count (test tool)");

        private static readonly Perf[] s_All = { Orders, Transfers, Swap, Census };
        private static long s_Frames;
        private static double s_FrameSeconds;

        private readonly string m_Name;
        private long m_Runs;
        private long m_Samples;
        private long m_Ticks;
        private long m_MaxTicks;

        private Perf(string name)
        {
            m_Name = name;
        }

        public static bool Enabled => Mod.Settings != null && Mod.Settings.MeasurePerformance;

        /// <summary>Counts a run of a job system; true if this run is to be timed.</summary>
        public bool NextSample() => Enabled && m_Runs++ % 64 == 0;

        /// <summary>Counts a run on the main thread and returns its start time, 0 if measuring is off.</summary>
        public long Begin()
        {
            if (!Enabled)
            {
                return 0;
            }

            m_Runs++;
            return Stopwatch.GetTimestamp();
        }

        public void End(long start)
        {
            if (start == 0)
            {
                return;
            }

            long ticks = Stopwatch.GetTimestamp() - start;
            m_Samples++;
            m_Ticks += ticks;
            m_MaxTicks = ticks > m_MaxTicks ? ticks : m_MaxTicks;
        }

        public static void Frame(float seconds)
        {
            if (Enabled)
            {
                s_Frames++;
                s_FrameSeconds += seconds;
            }
        }

        /// <summary>Log line since the last report, or null if nothing was measured. Starts again.</summary>
        public static string Report()
        {
            if (s_Frames == 0)
            {
                return null;
            }

            double ms = 1000.0 / Stopwatch.Frequency;
            var sb = new StringBuilder();
            sb.Append($"Performance over {s_Frames} frames, {s_FrameSeconds * 1000 / s_Frames:0.0} ms per frame:");
            foreach (Perf p in s_All)
            {
                double average = p.m_Samples > 0 ? p.m_Ticks * ms / p.m_Samples : 0;
                sb.Append($" [{p.m_Name}: {average * p.m_Runs / s_Frames:0.0000} ms per frame, {average:0.000} ms per run, max {p.m_MaxTicks * ms:0.000} ms, {p.m_Runs} runs]");
                p.m_Runs = p.m_Samples = p.m_Ticks = p.m_MaxTicks = 0;
            }

            s_Frames = 0;
            s_FrameSeconds = 0;
            return sb.ToString();
        }
    }
}
