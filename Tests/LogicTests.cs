using System;
using UnityEngine;
using QuestHeight;

static class T
{
    static int pass, fail;
    static void Check(string name, bool ok, string detail = "")
    {
        if (ok) pass++; else fail++;
        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name + (detail != "" ? "  [" + detail + "]" : ""));
    }

    // Feed a detector 72 Hz frames. Returns seconds until completion, or -1.
    static float Run(HoldDetector d, float seconds, Func<float, Vector3> pos, Func<float, Quaternion> rot, Func<float, bool> tracked = null)
    {
        float dt = 1f / 72f;
        for (float t = 0f; t < seconds; t += dt)
        {
            d.Update(dt, pos(t), rot(t), tracked == null || tracked(t));
            if (d.Completed) return t + dt;
        }
        return -1f;
    }

    static Quaternion Flat => Quaternion.identity;

    static readonly Random rnd = new Random(7);
    static float N(float s) { return (float)((rnd.NextDouble() * 2 - 1) * s); }

    static void Main()
    {
        Vector3 p = new Vector3(0.3f, 0.04f, 0.5f);
        Quaternion rest = Quaternion.Euler(-40f, 0f, 0f);   // pretend the reported pose has a 40 degree pitch offset

        // FLOOR MODE (no tilt judgement, controller only has to be buttons up, not on its side, and still)
        var d = new HoldDetector();
        float done = Run(d, 3f, t => p, t => Quaternion.identity);
        Check("floor: still completes near 1.5 s", done > 1.45f && done < 1.75f, "t=" + done);
        Check("floor: value equals the height", Mathf.Abs(d.Value - 0.04f) < 1e-4f, "v=" + d.Value);

        d = new HoldDetector();
        done = Run(d, 3f, t => p, t => rest);
        Check("floor: 40 degree pose offset still completes", done > 0f, "t=" + done);
        Vector3 expect = (Quaternion.Inverse(rest) * Vector3.up);
        Check("floor: MeanUp equals the resting orientation", Vector3.Dot(d.MeanUp, expect) > 0.9999f, "dot=" + Vector3.Dot(d.MeanUp, expect));
        Vector3 flatUp = d.MeanUp;

        d = new HoldDetector();
        done = Run(d, 4f, t => p + new Vector3(N(0.0004f), N(0.0004f), N(0.0004f)), t => Quaternion.Euler(-40f + N(0.3f), N(0.3f), N(0.3f)));
        Check("floor: 0.4 mm tracking jitter still completes", done > 0f, "t=" + done + " speed=" + d.Speed);

        d = new HoldDetector();
        done = Run(d, 4f, t => p + new Vector3(0.2f * t, 0f, 0f), t => rest);
        Check("floor: moving controller never completes", done < 0f);

        d = new HoldDetector();
        Run(d, 0.6f, t => p, t => Quaternion.Euler(0f, 0f, 180f));
        Check("floor: buttons down reports SideUp", d.Reason == HoldReason.SideUp, d.Reason.ToString());
        d = new HoldDetector();
        Run(d, 0.6f, t => p, t => Quaternion.Euler(0f, 0f, 60f));
        Check("floor: lying on its side reports SideUp", d.Reason == HoldReason.SideUp, d.Reason.ToString());
        d = new HoldDetector();
        Run(d, 0.5f, t => p, t => rest, t => false);
        Check("untracked reason", d.Reason == HoldReason.NotTracked, d.Reason.ToString());

        // HEAD MODE (level against the resting orientation from the floor step)
        d = new HoldDetector { RequireFlat = true, FlatUp = flatUp, MaxSpeed = 0.05f, MaxRange = 0.03f, TiltChangeDeg = 3f };
        done = Run(d, 3f, t => p, t => rest);
        Check("head: same orientation as the floor completes", done > 0f, "t=" + done);

        d = new HoldDetector { RequireFlat = true, FlatUp = flatUp };
        done = Run(d, 4f, t => p, t => rest * Quaternion.Euler(-12f, 0f, 0f));
        Check("head: 12 degrees off never completes", done < 0f);
        Check("head: 12 degrees off reports Tilted", d.Reason == HoldReason.Tilted, d.Reason.ToString());
        Check("head: tilt reads about 12 degrees", Mathf.Abs(d.TiltDeg - 12f) < 0.5f, "tilt=" + d.TiltDeg);

        d = new HoldDetector { RequireFlat = true, FlatUp = flatUp };
        done = Run(d, 3f, t => p, t => rest * Quaternion.Euler(-5f, 0f, 0f));
        Check("head: 5 degrees steady completes", done > 0f, "t=" + done);

        d = new HoldDetector { RequireFlat = true, FlatUp = flatUp, TiltChangeDeg = 2.5f };
        done = Run(d, 4f, t => p, t => rest * Quaternion.Euler(t < 0.7f ? -3f : -6.5f, 0f, 0f));
        Check("head: tilt change restarts the countdown", done > 2.1f && done < 2.5f, "t=" + done);

        d = new HoldDetector { RequireFlat = true, FlatUp = flatUp };
        Run(d, 0.3f, t => p, t => rest * Quaternion.Euler(-6f, 0f, 0f));
        Check("head: front raised gives positive front/back", d.TiltFrontBack > 5f && Mathf.Abs(d.TiltLeftRight) < 1f, "fb=" + d.TiltFrontBack + " lr=" + d.TiltLeftRight);
        d = new HoldDetector { RequireFlat = true, FlatUp = flatUp };
        Run(d, 0.3f, t => p, t => rest * Quaternion.Euler(0f, 0f, 6f));
        Check("head: right raised gives positive left/right", d.TiltLeftRight > 4f && Mathf.Abs(d.TiltFrontBack) < 1f, "lr=" + d.TiltLeftRight + " fb=" + d.TiltFrontBack);

        d = new HoldDetector { RequireFlat = true, FlatUp = flatUp };
        done = Run(d, 4f, t => p, t => rest, t => !(t > 0.6f && t < 0.65f));
        Check("0.05 s tracking glitch is tolerated", done > 1.5f && done < 1.9f, "t=" + done);
        d = new HoldDetector { RequireFlat = true, FlatUp = flatUp };
        done = Run(d, 4f, t => p, t => rest, t => !(t > 0.6f && t < 0.9f));
        Check("0.3 s tracking glitch restarts", done > 2.2f, "t=" + done);

        d = new HoldDetector { RequireFlat = true, FlatUp = flatUp, MaxRange = 0.03f };
        done = Run(d, 1.45f, t => p + new Vector3(0f, 0.045f * (t / 1.45f), 0f), t => rest);
        Check("head: height drift above 3 cm does not complete", done < 0f);

        // Height maths: vertical only, any horizontal offset ignored.
        Check("height is the vertical difference", Mathf.Abs(HeightMath.Height(0.05f, 1.85f) - 1.80f) < 1e-5f);
        Check("1.7272 m is 5 ft 8.0 in", HeightMath.FeetInches(1.7272f) == "5 ft 8.0 in", HeightMath.FeetInches(1.7272f));
        Check("1.8288 m is 6 ft 0.0 in", HeightMath.FeetInches(1.8288f) == "6 ft 0.0 in", HeightMath.FeetInches(1.8288f));
        Check("inches carry into feet", HeightMath.FeetInches(1.8286f) == "6 ft 0.0 in", HeightMath.FeetInches(1.8286f));
        Check("plausible range", HeightMath.Plausible(1.75f) && !HeightMath.Plausible(0.3f) && !HeightMath.Plausible(2.6f));

        Console.WriteLine("\n" + pass + " passed, " + fail + " failed");
        Environment.Exit(fail == 0 ? 0 : 1);
    }
}
