using UnityEngine;

namespace QuestHeight
{
    public enum Phase { Intro, Floor, Head, Result }

    public struct PanelState
    {
        public Phase Phase;
        public string StepLabel, Title, Hint, Note;
        public bool ShowGauge;          // progress ring
        public bool ShowBars;           // tilt bars (head step only)
        public string Debug;
        public int StepNumber;
        public float Progress;          // 0..1
        public bool Saved;
        public HoldReason Reason;
        public float TiltFrontBack, TiltLeftRight, TiltTolerance;
        public string Centimeters, FeetInches, KeyLetter, KeyText;
    }

    // The instruction panel: a quiet dark card with text, two tilt bars and a progress ring.
    public sealed class PanelView
    {
        const float W = 0.68f, H = 0.36f, X0 = -0.30f;
        const float BarLen = 0.30f, BarRange = 20f;
        readonly Transform _root;
        readonly DynamicLayer _shapes;
        readonly Label _step, _title, _hint, _note, _ringNum, _dbg, _fig, _unit, _feet, _key, _keyText, _lblFB, _lblLR;
        Vector3 _pos;
        float _yaw, _yawVel, _y;
        bool _placed;
        Phase _lastPhase = (Phase)(-1);
        float _enter;

        public PanelView(Transform appRoot)
        {
            var go = new GameObject("Panel");
            go.transform.SetParent(appRoot, false);
            _root = go.transform;
            _shapes = new DynamicLayer(appRoot, "PanelShapes", 0);

            _step = new Label(_root, "Step", Theme.FontLabel, Label.Face.Regular, TextAnchor.UpperLeft);
            _title = new Label(_root, "Title", Theme.FontTitle, Label.Face.Medium, TextAnchor.UpperLeft);
            _hint = new Label(_root, "Hint", Theme.FontBody, Label.Face.Regular, TextAnchor.UpperLeft);
            _note = new Label(_root, "Note", Theme.FontBody, Label.Face.Regular, TextAnchor.UpperLeft);
            _ringNum = new Label(_root, "RingNum", Theme.FontTitle, Label.Face.Medium, TextAnchor.MiddleCenter);
            _dbg = new Label(_root, "Debug", Theme.FontLabel, Label.Face.Mono, TextAnchor.LowerLeft);
            _dbg.SetColor(Theme.TextMuted);
            _fig = new Label(_root, "Figure", Theme.FontFigure, Label.Face.Medium, TextAnchor.LowerLeft);
            _unit = new Label(_root, "Unit", Theme.FontTitle, Label.Face.Regular, TextAnchor.LowerLeft);
            _feet = new Label(_root, "Feet", Theme.FontTitle, Label.Face.Regular, TextAnchor.UpperLeft);
            _key = new Label(_root, "Key", Theme.FontBody, Label.Face.Mono, TextAnchor.MiddleCenter);
            _keyText = new Label(_root, "KeyText", Theme.FontBody, Label.Face.Regular, TextAnchor.MiddleLeft);
            _lblFB = new Label(_root, "FB", Theme.FontLabel, Label.Face.Regular, TextAnchor.MiddleLeft);
            _lblLR = new Label(_root, "LR", Theme.FontLabel, Label.Face.Regular, TextAnchor.MiddleLeft);
            _step.SetColor(Theme.TextMuted);
            _title.SetColor(Theme.Text);
            _hint.SetColor(Theme.TextSecondary);
            _note.SetColor(Theme.TextMuted);
            _ringNum.SetColor(Theme.Text);
            _fig.SetColor(Theme.Text);
            _unit.SetColor(Theme.TextMuted);
            _feet.SetColor(Theme.TextSecondary);
            _key.SetColor(Theme.Text);
            _keyText.SetColor(Theme.TextSecondary);
            _lblFB.SetColor(Theme.TextMuted);
            _lblLR.SetColor(Theme.TextMuted);
            _lblFB.SetText("Front / back");
            _lblLR.SetText("Left / right");
        }

        public void Follow(Vector3 head, Quaternion headRot, float dt)
        {
            Vector3 f = headRot * Vector3.forward; f.y = 0f;
            float targetYaw = f.sqrMagnitude > 0.01f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : _yaw;
            if (!_placed)
            {
                _yaw = targetYaw; _y = head.y - 0.28f; _placed = true;
            }
            _yaw = Mathf.SmoothDampAngle(_yaw, targetYaw, ref _yawVel, 0.45f, 200f, dt);
            _y = Ease.Follow(_y, head.y - 0.28f, 0.35f, dt);
            Vector3 dir = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            _pos = new Vector3(head.x + dir.x * 0.95f, Mathf.Max(_y, 0.55f), head.z + dir.z * 0.95f);
            Vector3 toward = _pos - new Vector3(head.x, _pos.y, head.z);
            Quaternion rot = Quaternion.LookRotation(toward, Vector3.up) * Quaternion.Euler(12f, 0f, 0f);
            _root.SetPositionAndRotation(_pos, rot);
        }

        Color A(Color c, float a) { c.a *= a; return c; }

        public void Draw(PanelState s, float dt)
        {
            if (s.Phase != _lastPhase) { _lastPhase = s.Phase; _enter = 0f; }
            _enter += dt;
            float a = Ease.Out(_enter / Theme.Enter);
            float rise = -0.010f * (1f - a);

            var m = _root.localToWorldMatrix;
            _shapes.Begin();
            _shapes.SetSpace(m);
            _shapes.RoundRect(Vector2.zero, new Vector2(W + 0.004f, H + 0.004f), 0.032f, Theme.Hairline);
            _shapes.RoundRect(Vector2.zero, new Vector2(W, H), 0.030f, Theme.Card);

            bool result = s.Phase == Phase.Result;
            bool intro = s.Phase == Phase.Intro;

            Place(_step, new Vector3(X0, 0.150f + rise, 0f), s.StepLabel, a);
            Place(_title, new Vector3(X0, 0.112f + rise, 0f), s.Title, a);

            _hint.SetActive(!result);
            _note.SetActive(!string.IsNullOrEmpty(s.Note));
            _ringNum.SetActive(s.ShowGauge);
            _fig.SetActive(result); _unit.SetActive(result); _feet.SetActive(result);
            _key.SetActive(result); _keyText.SetActive(result);
            _lblFB.SetActive(s.ShowGauge && s.ShowBars); _lblLR.SetActive(s.ShowGauge && s.ShowBars);
            bool dbgOn = !string.IsNullOrEmpty(s.Debug) && s.ShowGauge;
            _dbg.SetActive(dbgOn);
            if (dbgOn) { _dbg.SetText(s.Debug); _dbg.PlaceLocal(new Vector3(X0, -0.172f + rise, 0f)); _dbg.SetAlpha(a); }

            if (!result) Place(_hint, new Vector3(X0, 0.020f + rise, 0f), s.Hint, a);
            if (!string.IsNullOrEmpty(s.Note))
                Place(_note, new Vector3(X0, (result ? -0.100f : -0.080f) + rise, 0f), s.Note, a);

            if (s.ShowGauge)
            {
                if (s.ShowBars)
                {
                    DrawBar(-0.088f, s.TiltFrontBack, s.TiltTolerance, a, s.Reason);
                    DrawBar(-0.128f, s.TiltLeftRight, s.TiltTolerance, a, s.Reason);
                    _lblFB.PlaceLocal(new Vector3(X0 + BarLen + 0.016f, -0.088f + rise, 0f));
                    _lblLR.PlaceLocal(new Vector3(X0 + BarLen + 0.016f, -0.128f + rise, 0f));
                    _lblFB.SetAlpha(a); _lblLR.SetAlpha(a);
                }
                DrawRing(new Vector2(0.245f, 0.020f), s, a);
                _ringNum.SetText(s.StepNumber.ToString());
                _ringNum.PlaceLocal(new Vector3(0.245f, 0.020f + rise, 0f));
                _ringNum.SetAlpha(s.Saved ? 0f : a);
            }

            if (result)
            {
                _fig.SetText(s.Centimeters);
                _fig.PlaceLocal(new Vector3(X0, -0.018f + rise, 0f));
                _fig.SetAlpha(a);
                float w = _fig.Width;
                _unit.SetText("cm");
                _unit.PlaceLocal(new Vector3(X0 + w + 0.016f, -0.014f + rise, 0f));
                _unit.SetAlpha(a);
                _feet.SetText(s.FeetInches);
                _feet.PlaceLocal(new Vector3(X0, -0.044f + rise, 0f));
                _feet.SetAlpha(a);

                Vector2 kc = new Vector2(X0 + 0.016f, -0.146f + rise);
                _shapes.RoundRect(kc, new Vector2(0.034f, 0.034f), 0.008f, A(Theme.Hairline, a));
                _shapes.RoundRect(kc, new Vector2(0.031f, 0.031f), 0.007f, A(Theme.Raised, a));
                _key.SetText(s.KeyLetter);
                _key.PlaceLocal(new Vector3(kc.x, kc.y, 0f));
                _key.SetAlpha(a);
                _keyText.SetText(s.KeyText);
                _keyText.PlaceLocal(new Vector3(X0 + 0.044f, kc.y, 0f));
                _keyText.SetAlpha(a);
            }
            _shapes.End();
        }

        void Place(Label l, Vector3 local, string text, float a)
        {
            l.SetText(text ?? "");
            l.PlaceLocal(local);
            l.SetAlpha(a);
        }

        void DrawBar(float y, float tilt, float tol, float a, HoldReason reason)
        {
            float cx = X0 + BarLen * 0.5f;
            _shapes.Rect(new Vector2(cx, y), new Vector2(BarLen, 0.004f), A(Theme.Hairline, a));
            _shapes.Rect(new Vector2(cx, y), new Vector2(0.0025f, 0.018f), A(Theme.TextSecondary, a));   // 0 degrees
            float zone = Mathf.Clamp01(tol / BarRange) * BarLen;
            _shapes.Rect(new Vector2(cx, y), new Vector2(zone, 0.012f), A(Theme.TextMuted, 0.22f * a));
            bool usable = reason != HoldReason.NotTracked && reason != HoldReason.SideUp;
            float t = usable ? Mathf.Clamp(tilt / BarRange, -1f, 1f) : 0f;
            bool inside = usable && Mathf.Abs(tilt) <= tol;
            Color c = !usable ? Theme.TextMuted : (inside ? Theme.Accent : Theme.TextSecondary);
            _shapes.RoundRect(new Vector2(cx + t * BarLen * 0.5f, y), new Vector2(0.008f, 0.024f), 0.004f, A(c, a));
        }

        void DrawRing(Vector2 c, PanelState s, float a)
        {
            Vector3 n = new Vector3(0f, 0f, -1f), up = Vector3.up;
            Vector3 ctr = new Vector3(c.x, c.y, 0f);
            _shapes.Arc(ctr, n, up, 0.066f, 0.075f, 0f, 360f, A(Theme.Hairline, a * 1.6f), 16);
            float p = s.Saved ? 1f : s.Progress;
            if (p > 0.001f) _shapes.Arc(ctr, n, up, 0.064f, 0.077f, 0f, 360f * p, A(Theme.Accent, a), 16);
            if (s.Saved)
            {
                Vector3 eye = new Vector3(0f, 0f, -3f);
                Vector3 p0 = ctr + new Vector3(-0.022f, 0.000f, 0f);
                Vector3 p1 = ctr + new Vector3(-0.006f, -0.018f, 0f);
                Vector3 p2 = ctr + new Vector3(0.026f, 0.022f, 0f);
                _shapes.Ribbon(p0, p1, 0.008f, A(Theme.Accent, a), eye);
                _shapes.Ribbon(p1, p2, 0.008f, A(Theme.Accent, a), eye);
            }
        }
    }
}
