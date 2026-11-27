using System.Diagnostics;

namespace DreamscapeRPG.Shared.Physics;

/// <summary>
/// Instrumentation for the entity-vs-entity collision path, split by stage so a failure can be blamed on
/// the stage that caused it rather than the stage where it became visible.
/// <para>
/// The two decisive counters are <see cref="Stats.MissedPairs"/> and <see cref="Stats.ResidualOverlaps"/>,
/// because they separate the two ways this path fails and those failures are indistinguishable from inside
/// the game — both read as "I can push through people":
/// </para>
/// <list type="bullet">
/// <item><description>
/// <b>Acquisition failure.</b> Two entities overlap and the broadphase never reports the pair, so
/// resolution is never asked to run. Measured by brute-force comparison against the broadphase's answer.
/// </description></item>
/// <item><description>
/// <b>Resolution failure.</b> The pair is found, resolution runs, and they are still overlapping
/// afterwards. Measured by re-testing every pair after resolving.
/// </description></item>
/// </list>
/// <para>
/// Every member is declared unconditionally and only the bodies are compiled out. A <c>[Conditional]</c>
/// method still has to exist for the compiler to see the attribute and drop the call — declaring these
/// inside the <c>#if</c> breaks every caller in the build where telemetry is off.
/// </para>
/// </summary>
public static class CollisionProbe
{
    /// <summary>
    /// Brute-force ground truth is O(n^2). Cheap at a few dozen entities and invaluable while this path is
    /// under suspicion, but turn it off before drawing conclusions about collision's real cost.
    /// </summary>
    public static bool VerifyBroadphase { get; set; } = true;

    public static bool Enabled { get; set; } = true;

    public struct Stats
    {
        public long Ticks;
        public long Entities;

        // --- acquisition -------------------------------------------------------------------------
        /// <summary>Unique pairs the broadphase considered.</summary>
        public long Candidates;
        /// <summary>Candidates that genuinely overlap on an AABB test.</summary>
        public long BroadphaseOverlaps;
        /// <summary>Overlapping pairs found by brute force. Ground truth when VerifyBroadphase is on.</summary>
        public long TrueOverlaps;
        /// <summary>Overlapping pairs the broadphase FAILED to report. Nonzero means acquisition is broken.</summary>
        public long MissedPairs;

        // --- narrow phase ------------------------------------------------------------------------
        public long Manifolds;
        public long AxisX;
        public long AxisY;
        public double PenetrationSum;
        public double PenetrationMax;

        // --- resolution --------------------------------------------------------------------------
        public long Resolved;
        public double CorrectionSum;
        public double CorrectionMax;
        public double VelocityCancelledSum;
        /// <summary>Pairs still overlapping after resolution ran. Nonzero means resolution is failing.</summary>
        public long ResidualOverlaps;
        public double ResidualDepthMax;

        // --- cost --------------------------------------------------------------------------------
        public long BroadTicks;
        public long NarrowTicks;
        public long ResolveTicks;
        public long VerifyTicks;

        public void Add(in Stats w)
        {
            Ticks += w.Ticks; Entities += w.Entities;
            Candidates += w.Candidates; BroadphaseOverlaps += w.BroadphaseOverlaps;
            TrueOverlaps += w.TrueOverlaps; MissedPairs += w.MissedPairs;
            Manifolds += w.Manifolds; AxisX += w.AxisX; AxisY += w.AxisY;
            PenetrationSum += w.PenetrationSum;
            Resolved += w.Resolved; CorrectionSum += w.CorrectionSum;
            VelocityCancelledSum += w.VelocityCancelledSum;
            ResidualOverlaps += w.ResidualOverlaps;
            BroadTicks += w.BroadTicks; NarrowTicks += w.NarrowTicks;
            ResolveTicks += w.ResolveTicks; VerifyTicks += w.VerifyTicks;

            if (w.PenetrationMax > PenetrationMax) PenetrationMax = w.PenetrationMax;
            if (w.CorrectionMax > CorrectionMax) CorrectionMax = w.CorrectionMax;
            if (w.ResidualDepthMax > ResidualDepthMax) ResidualDepthMax = w.ResidualDepthMax;
        }
    }

#if DREAMSCAPE_TELEMETRY
    private static Stats _session;
    private static Stats _window;
#endif

    [Conditional("DREAMSCAPE_TELEMETRY")]
    public static void BeginTick(int entityCount)
    {
#if DREAMSCAPE_TELEMETRY
        if (!Enabled) return;
        _window.Ticks++;
        _window.Entities += entityCount;
#endif
    }

    [Conditional("DREAMSCAPE_TELEMETRY")]
    public static void RecordBroadphase(int candidates, int overlapping, long elapsedTicks)
    {
#if DREAMSCAPE_TELEMETRY
        if (!Enabled) return;
        _window.Candidates += candidates;
        _window.BroadphaseOverlaps += overlapping;
        _window.BroadTicks += elapsedTicks;
#endif
    }

    /// <summary>Ground truth from the O(n^2) sweep, plus how many of those the broadphase never offered.</summary>
    [Conditional("DREAMSCAPE_TELEMETRY")]
    public static void RecordVerification(int trueOverlaps, int missed, long elapsedTicks)
    {
#if DREAMSCAPE_TELEMETRY
        if (!Enabled) return;
        _window.TrueOverlaps += trueOverlaps;
        _window.MissedPairs += missed;
        _window.VerifyTicks += elapsedTicks;
#endif
    }

    [Conditional("DREAMSCAPE_TELEMETRY")]
    public static void RecordManifold(bool axisIsX, float penetration)
    {
#if DREAMSCAPE_TELEMETRY
        if (!Enabled) return;
        _window.Manifolds++;
        if (axisIsX) _window.AxisX++; else _window.AxisY++;
        _window.PenetrationSum += penetration;
        if (penetration > _window.PenetrationMax) _window.PenetrationMax = penetration;
#endif
    }

    [Conditional("DREAMSCAPE_TELEMETRY")]
    public static void RecordNarrowphase(long elapsedTicks)
    {
#if DREAMSCAPE_TELEMETRY
        if (Enabled) _window.NarrowTicks += elapsedTicks;
#endif
    }

    [Conditional("DREAMSCAPE_TELEMETRY")]
    public static void RecordResolution(float correctionMagnitude, float velocityCancelled)
    {
#if DREAMSCAPE_TELEMETRY
        if (!Enabled) return;
        _window.Resolved++;
        _window.CorrectionSum += correctionMagnitude;
        _window.VelocityCancelledSum += velocityCancelled;
        if (correctionMagnitude > _window.CorrectionMax) _window.CorrectionMax = correctionMagnitude;
#endif
    }

    [Conditional("DREAMSCAPE_TELEMETRY")]
    public static void RecordResolveCost(long elapsedTicks)
    {
#if DREAMSCAPE_TELEMETRY
        if (Enabled) _window.ResolveTicks += elapsedTicks;
#endif
    }

    /// <summary>A pair that was resolved and is still overlapping afterwards.</summary>
    [Conditional("DREAMSCAPE_TELEMETRY")]
    public static void RecordResidual(float depth)
    {
#if DREAMSCAPE_TELEMETRY
        if (!Enabled) return;
        _window.ResidualOverlaps++;
        if (depth > _window.ResidualDepthMax) _window.ResidualDepthMax = depth;
#endif
    }

    /// <summary>Folds the window into the session total and returns it. Call once per reporting window.</summary>
    public static Stats Drain()
    {
#if DREAMSCAPE_TELEMETRY
        Stats w = _window;
        _session.Add(w);
        _window = default;
        return w;
#else
        return default;
#endif
    }

    public static Stats Session
    {
        get
        {
#if DREAMSCAPE_TELEMETRY
            return _session;
#else
            return default;
#endif
        }
    }

    public static string FormatReport()
    {
#if DREAMSCAPE_TELEMETRY
        Stats s = _session;
        s.Add(_window);   // include the un-drained tail

        if (s.Ticks == 0)
            return "Collision: never ran.";

        double freq = Stopwatch.Frequency;
        var sb = new System.Text.StringBuilder(1200);

        sb.AppendLine("Collision path");
        sb.AppendLine($"    ticks run       : {s.Ticks:N0}   mean {(double)s.Entities / s.Ticks:F1} entities");
        sb.AppendLine();

        sb.AppendLine("  acquisition");
        sb.AppendLine($"    candidates      : {s.Candidates:N0}   of which overlapping {s.BroadphaseOverlaps:N0}");
        if (VerifyBroadphase)
        {
            double missRate = s.TrueOverlaps == 0 ? 0 : 100.0 * s.MissedPairs / s.TrueOverlaps;
            sb.AppendLine($"    true overlaps   : {s.TrueOverlaps:N0}   (brute force ground truth)");
            sb.AppendLine($"    MISSED pairs    : {s.MissedPairs:N0}   ({missRate:F2}% of real overlaps)"
                        + (s.MissedPairs > 0
                            ? "   <- broadphase is not finding real contacts"
                            : "   <- acquisition is sound"));
        }
        else
        {
            sb.AppendLine("    true overlaps   : not verified (VerifyBroadphase off)");
        }
        sb.AppendLine();

        sb.AppendLine("  narrow phase");
        sb.AppendLine($"    manifolds       : {s.Manifolds:N0}   axis X {s.AxisX:N0} / Y {s.AxisY:N0}");
        sb.AppendLine($"    penetration     : mean {(s.Manifolds == 0 ? 0 : s.PenetrationSum / s.Manifolds):F4}, "
                    + $"max {s.PenetrationMax:F4}");
        sb.AppendLine();

        sb.AppendLine("  resolution");
        sb.AppendLine($"    resolved        : {s.Resolved:N0}");
        sb.AppendLine($"    correction      : mean {(s.Resolved == 0 ? 0 : s.CorrectionSum / s.Resolved):F4}, "
                    + $"max {s.CorrectionMax:F4}");
        sb.AppendLine($"    velocity killed : {s.VelocityCancelledSum:F2} total");
        sb.AppendLine($"    RESIDUAL overlap: {s.ResidualOverlaps:N0}, deepest {s.ResidualDepthMax:F4}"
                    + (s.ResidualOverlaps > 0
                        ? "   <- resolution is not separating them"
                        : "   <- everything separated"));
        sb.AppendLine();

        sb.AppendLine("  cost (ms/tick)");
        sb.AppendLine($"    broadphase      : {s.BroadTicks * 1000.0 / freq / s.Ticks:F4}");
        sb.AppendLine($"    narrow phase    : {s.NarrowTicks * 1000.0 / freq / s.Ticks:F4}");
        sb.AppendLine($"    resolution      : {s.ResolveTicks * 1000.0 / freq / s.Ticks:F4}");
        if (VerifyBroadphase)
            sb.AppendLine($"    verification    : {s.VerifyTicks * 1000.0 / freq / s.Ticks:F4}   (diagnostic only, O(n^2))");

        return sb.ToString();
#else
        return "";
#endif
    }
}
