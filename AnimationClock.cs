namespace DesktopSeasons;

// Accumulate presentation time independently from the time used for motion.
// Keep fractional frames on displays whose refresh rate is not a multiple of the target.
internal struct AnimationClock
{
    private TimeSpan? previous;
    private double remainder, pending;

    internal double Step(TimeSpan timestamp, int fps)
    {
        if (previous is not { } last)
        {
            previous = timestamp;
            return 0;
        }
        if (timestamp <= last) return 0;
        previous = timestamp;

        double elapsed = (timestamp - last).TotalSeconds;
        pending += elapsed;
        double interval = 1d / fps;
        // A late frame is often followed by a short one. Keep up to one
        // interval of credit, so the short frame can still be presented.
        remainder += elapsed;
        // Allow jitter without silently raising a 60 FPS cap to 64 FPS.
        double tolerance = interval * .1;
        if (remainder < interval - tolerance) return 0;
        remainder = Math.Clamp(remainder - interval, -tolerance, interval);
        // At 32 Hz a deliberate skip for a 30 FPS target spans 62.5 ms.
        // Preserve both normal refresh periods but cap long stalls.
        double dt = pending > 2 * interval + tolerance ? Math.Min(pending, .05) : pending;
        pending = 0;
        return dt;
    }
}
