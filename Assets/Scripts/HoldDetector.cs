using System.Collections.Generic;
using UnityEngine;

namespace QuestHeight
{
    public enum HoldReason { NotTracked, SideUp, Tilted, Moving, Holding }

    // Watches one controller. A reading counts when the controller is tracked, has its button
    // side up, is still and (for the head step) is level. The ring fills while all of that stays
    // true and the reading is the mean height over the hold.
    //
    // "Level" is not assumed from the controller's own axes, because the reported pose carries an
    // offset and a controller resting on the floor sits at its own rest angle. The floor step
    // measures that resting orientation (MeanUp, in controller axes). The head step then guides
    // the controller back to exactly that orientation (FlatUp).
    public sealed class HoldDetector
    {
        public float HoldSeconds = Theme.HoldSeconds;
        public float MaxSpeed = 0.03f;      // m/s, measured over SpeedWindow
        public float MaxRange = 0.015f;     // m, allowed height drift during the hold
        public float MaxTiltDeg = 8f;       // only used when RequireFlat
        public float MaxRollDeg = 30f;      // floor step: controller must not lie on its side
        public float Grace = 0.15f;         // s of bad input tolerated before the ring resets
        public float TiltChangeDeg = 2.5f;  // moving the tilt more than this during the hold restarts it
        public float SpeedWindow = 0.30f;   // s
        public bool RequireFlat;            // head step: compare against FlatUp
        public Vector3 FlatUp = Vector3.up; // world up in controller axes when the controller is flat

        public float Progress01 { get; private set; }
        public HoldReason Reason { get; private set; } = HoldReason.NotTracked;
        public float TiltFrontBack { get; private set; }   // degrees, + = front end raised
        public float TiltLeftRight { get; private set; }   // degrees, + = right side raised
        public float TiltDeg { get; private set; }         // total tilt away from flat, degrees
        public float Speed { get; private set; }           // m/s over the window
        public float HeldSeconds { get { return _held; } }
        public bool Completed { get; private set; }
        public float Value { get; private set; }
        public Vector3 MeanUp { get; private set; } = Vector3.up;

        struct Sample { public float T; public Vector3 P; }

        float _held, _bad, _refFB, _refLR, _clock;
        bool _refSet;
        readonly List<Sample> _win = new List<Sample>(64);
        readonly List<float> _t = new List<float>(256);
        readonly List<float> _y = new List<float>(256);
        readonly List<Vector3> _u = new List<Vector3>(256);

        public void Reset()
        {
            _held = 0f; _bad = 0f; _refSet = false; _clock = 0f;
            Progress01 = 0f; Completed = false; Value = 0f; Speed = 99f;
            _win.Clear(); _t.Clear(); _y.Clear(); _u.Clear();
            Reason = HoldReason.NotTracked;
        }

        public void Update(float dt, Vector3 pos, Quaternion rot, bool tracked)
        {
            if (Completed) return;
            dt = Mathf.Max(dt, 0.0001f);
            _clock += dt;

            // World up expressed in the controller's own axes.
            Vector3 u = Quaternion.Inverse(rot) * Vector3.up;
            Vector3 a = RequireFlat ? FlatUp.normalized : Vector3.up;
            Vector3 r = Vector3.right - a * Vector3.Dot(Vector3.right, a);
            r = r.sqrMagnitude < 1e-6f ? Vector3.right : r.normalized;
            Vector3 f = Vector3.Cross(r, a);
            TiltFrontBack = Mathf.Asin(Mathf.Clamp(Vector3.Dot(u, f), -1f, 1f)) * Mathf.Rad2Deg;
            TiltLeftRight = Mathf.Asin(Mathf.Clamp(Vector3.Dot(u, r), -1f, 1f)) * Mathf.Rad2Deg;
            float cosT = Mathf.Clamp(Vector3.Dot(u, a), -1f, 1f);
            TiltDeg = Mathf.Acos(cosT) * Mathf.Rad2Deg;

            // Speed over a short window, so tracking jitter does not read as movement.
            _win.Add(new Sample { T = _clock, P = pos });
            while (_win.Count > 2 && _clock - _win[1].T >= SpeedWindow) _win.RemoveAt(0);
            float span = _clock - _win[0].T;
            Speed = span >= SpeedWindow * 0.66f ? (pos - _win[0].P).magnitude / span : 99f;

            HoldReason reason;
            if (!tracked) reason = HoldReason.NotTracked;
            else if (RequireFlat ? cosT < 0.5f : (u.y < 0.1f || Mathf.Abs(TiltLeftRight) > MaxRollDeg)) reason = HoldReason.SideUp;
            else if (RequireFlat && TiltDeg > MaxTiltDeg) reason = HoldReason.Tilted;
            else if (Speed > MaxSpeed) reason = HoldReason.Moving;
            else reason = HoldReason.Holding;
            Reason = reason;

            if (reason == HoldReason.Holding)
            {
                _bad = 0f;
                if (!_refSet) { _refFB = TiltFrontBack; _refLR = TiltLeftRight; _refSet = true; }
                // Guidance keeps pointing toward flat, but touching the tilt restarts the countdown.
                if (Mathf.Abs(TiltFrontBack - _refFB) > TiltChangeDeg || Mathf.Abs(TiltLeftRight - _refLR) > TiltChangeDeg)
                {
                    SoftReset();
                    return;
                }
                _held += dt;
                _t.Add(_held); _y.Add(pos.y); _u.Add(u);

                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = 0; i < _y.Count; i++) { lo = Mathf.Min(lo, _y[i]); hi = Mathf.Max(hi, _y[i]); }
                if (hi - lo > MaxRange) { SoftReset(); return; }

                Progress01 = Mathf.Clamp01(_held / HoldSeconds);
                if (_held >= HoldSeconds)
                {
                    // Skip the first quarter while the controller settles.
                    float from = HoldSeconds * 0.25f, sum = 0f; int n = 0;
                    Vector3 us = Vector3.zero;
                    for (int i = 0; i < _y.Count; i++)
                        if (_t[i] >= from) { sum += _y[i]; us += _u[i]; n++; }
                    Value = n > 0 ? sum / n : pos.y;
                    MeanUp = us.sqrMagnitude > 1e-6f ? us.normalized : u;
                    Completed = true;
                    Progress01 = 1f;
                }
            }
            else
            {
                _bad += dt;
                if (_bad > Grace) SoftReset();
            }
        }

        void SoftReset()
        {
            _held = 0f; Progress01 = 0f; _t.Clear(); _y.Clear(); _u.Clear(); _refSet = false;
        }
    }
}
