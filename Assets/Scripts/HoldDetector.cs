using System.Collections.Generic;
using UnityEngine;

namespace QuestHeight
{
    public enum HoldReason { NotTracked, SideUp, Tilted, Moving, Holding }

    // Watches one controller. A reading counts when the controller is tracked, has its button
    // side up, is within a tilt limit and is still. The ring fills while all of that stays true
    // and the reading is the mean height over the hold.
    public sealed class HoldDetector
    {
        public float HoldSeconds = Theme.HoldSeconds;
        public float MaxSpeed = 0.03f;      // m/s
        public float MaxRange = 0.015f;     // m, allowed height drift during the hold
        public float MaxTiltDeg = 8f;
        public float Grace = 0.10f;         // s of bad input tolerated before the ring resets
        public float TiltChangeDeg = 1.5f;  // moving the tilt more than this during the hold restarts it

        public float Progress01 { get; private set; }
        public HoldReason Reason { get; private set; } = HoldReason.NotTracked;
        public float TiltFrontBack { get; private set; }   // degrees, + = front end raised
        public float TiltLeftRight { get; private set; }   // degrees, + = right side raised
        public float TiltDeg { get; private set; }         // total tilt away from flat, degrees
        public bool Completed { get; private set; }
        public float Value { get; private set; }

        float _held, _bad, _speed, _refFB, _refLR;
        bool _refSet;
        Vector3 _lastPos;
        bool _hasLast;
        readonly List<float> _t = new List<float>(256);
        readonly List<float> _y = new List<float>(256);

        public void Reset()
        {
            _held = 0f; _bad = 0f; _speed = 0f; _hasLast = false; _refSet = false;
            Progress01 = 0f; Completed = false; Value = 0f;
            _t.Clear(); _y.Clear();
            Reason = HoldReason.NotTracked;
        }

        public void Update(float dt, Vector3 pos, Quaternion rot, bool tracked)
        {
            if (Completed) return;
            dt = Mathf.Max(dt, 0.0001f);

            // World up expressed in the controller's own axes.
            Vector3 u = Quaternion.Inverse(rot) * Vector3.up;
            TiltFrontBack = Mathf.Asin(Mathf.Clamp(u.z, -1f, 1f)) * Mathf.Rad2Deg;
            TiltLeftRight = Mathf.Asin(Mathf.Clamp(u.x, -1f, 1f)) * Mathf.Rad2Deg;
            float tilt = Mathf.Acos(Mathf.Clamp(u.y, -1f, 1f)) * Mathf.Rad2Deg;
            TiltDeg = tilt;

            if (_hasLast)
            {
                float inst = (pos - _lastPos).magnitude / dt;
                _speed = Mathf.Lerp(_speed, inst, 0.3f);
            }
            _lastPos = pos; _hasLast = true;

            HoldReason r;
            if (!tracked) r = HoldReason.NotTracked;
            else if (u.y < 0.5f) r = HoldReason.SideUp;
            else if (tilt > MaxTiltDeg) r = HoldReason.Tilted;
            else if (_speed > MaxSpeed) r = HoldReason.Moving;
            else r = HoldReason.Holding;
            Reason = r;

            if (r == HoldReason.Holding)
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
                _t.Add(_held); _y.Add(pos.y);

                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = 0; i < _y.Count; i++) { lo = Mathf.Min(lo, _y[i]); hi = Mathf.Max(hi, _y[i]); }
                if (hi - lo > MaxRange) { SoftReset(); return; }

                Progress01 = Mathf.Clamp01(_held / HoldSeconds);
                if (_held >= HoldSeconds)
                {
                    // Skip the first quarter while the controller settles.
                    float from = HoldSeconds * 0.25f, sum = 0f; int n = 0;
                    for (int i = 0; i < _y.Count; i++)
                        if (_t[i] >= from) { sum += _y[i]; n++; }
                    Value = n > 0 ? sum / n : pos.y;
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
            _held = 0f; Progress01 = 0f; _t.Clear(); _y.Clear(); _refSet = false;
        }
    }
}
