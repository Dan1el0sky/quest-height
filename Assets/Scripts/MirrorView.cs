using UnityEngine;

namespace QuestHeight
{
    public struct BodyPose
    {
        public Vector3 Head;
        public Quaternion HeadRot;
        public bool LeftTracked, RightTracked;
        public Vector3 LeftHand, RightHand;
    }

    // A virtual mirror floating in the room. It is a very light glass pane with a ruler along its
    // edge. The figure behind it is the user reflected across the pane. Head and hands are tracked
    // and drawn solid. Everything else (neck, shoulders, torso, arms, legs) is estimated from
    // them and drawn dashed and dimmer.
    public sealed class MirrorView
    {
        const float PaneW = 1.10f, PaneH = 2.20f, Distance = 1.5f;
        readonly DynamicLayer _shapes, _figure;
        readonly Label[] _ruler = new Label[5];
        readonly Label _lineLabel, _legTracked, _legEstimated;
        Vector3 _m, _f, _r, _n;      // pane bottom centre, forward, right, normal toward the user
        float _bodyYaw;
        bool _yawSet;

        public bool Placed { get; private set; }
        public Vector3 Center { get { return _m; } }
        public Vector3 Forward { get { return _f; } }

        public MirrorView(Transform appRoot)
        {
            _shapes = new DynamicLayer(appRoot, "MirrorShapes", -2);
            _figure = new DynamicLayer(appRoot, "MirrorFigure", -1);
            for (int i = 0; i < _ruler.Length; i++)
            {
                _ruler[i] = new Label(appRoot, "Ruler" + i, Theme.FontLabel, Label.Face.Mono, TextAnchor.MiddleLeft);
                _ruler[i].SetColor(Theme.TextMuted);
                _ruler[i].SetText((i * 50).ToString());
            }
            _lineLabel = new Label(appRoot, "LineLabel", Theme.FontBody, Label.Face.Medium, TextAnchor.MiddleLeft, 30);
            _lineLabel.SetColor(Theme.Text);
            _legTracked = new Label(appRoot, "LegTracked", Theme.FontLabel, Label.Face.Regular, TextAnchor.MiddleLeft);
            _legEstimated = new Label(appRoot, "LegEstimated", Theme.FontLabel, Label.Face.Regular, TextAnchor.MiddleLeft);
            _legTracked.SetColor(Theme.TextSecondary);
            _legEstimated.SetColor(Theme.TextSecondary);
            _legTracked.SetText("Tracked");
            _legEstimated.SetText("Estimated");
        }

        public void Place(Vector3 head, Quaternion headRot, float floorY)
        {
            Vector3 f = headRot * Vector3.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
            _f = f.normalized;
            _r = Vector3.Cross(Vector3.up, _f);
            _n = -_f;
            _m = new Vector3(head.x, floorY, head.z) + _f * Distance;
            Placed = true;
        }

        Vector3 Reflect(Vector3 p) { return p - 2f * Vector3.Dot(p - _m, _n) * _n; }

        // lineHeight < 0 means no height line yet.
        public void Draw(BodyPose b, float floorY, float estHeight, float lineHeight, bool lineLocked, string lineText, float fade, float dt)
        {
            if (!Placed) return;
            _shapes.Alpha = fade; _figure.Alpha = fade;
            _shapes.SetActive(fade > 0.01f); _figure.SetActive(fade > 0.01f);
            for (int i = 0; i < _ruler.Length; i++) { _ruler[i].SetActive(fade > 0.01f); _ruler[i].SetAlpha(fade); }
            _legTracked.SetActive(fade > 0.01f); _legEstimated.SetActive(fade > 0.01f);
            _legTracked.SetAlpha(fade); _legEstimated.SetAlpha(fade); _lineLabel.SetAlpha(fade);
            if (fade <= 0.01f) { _lineLabel.SetActive(false); return; }
            // Keep the pane's floor in step with the measured floor.
            _m.y = floorY;
            Quaternion paneRot = Quaternion.LookRotation(_f, Vector3.up);
            Matrix4x4 pane = Matrix4x4.TRS(_m, paneRot, Vector3.one);

            _shapes.Begin();
            _shapes.SetSpace(pane);
            float hw = PaneW * 0.5f;
            _shapes.Rect(new Vector2(0f, PaneH * 0.5f), new Vector2(PaneW, PaneH), Theme.GlassFill);
            Color fr = Theme.GlassFrame;
            _shapes.Rect(new Vector2(-hw, PaneH * 0.5f), new Vector2(0.004f, PaneH), fr);
            _shapes.Rect(new Vector2(hw, PaneH * 0.5f), new Vector2(0.004f, PaneH), fr);
            _shapes.Rect(new Vector2(0f, PaneH), new Vector2(PaneW, 0.004f), fr);
            _shapes.Rect(new Vector2(0f, 0f), new Vector2(PaneW + 0.24f, 0.004f), fr);   // floor line

            // Ruler: a tick every 10 cm, longer every 50 cm.
            for (int cm = 0; cm <= 200; cm += 10)
            {
                bool major = cm % 50 == 0;
                float len = major ? 0.06f : 0.03f;
                _shapes.Rect(new Vector2(-hw + len * 0.5f, cm * 0.01f), new Vector2(len, 0.0025f),
                    Theme.With(Theme.TextMuted, major ? 0.9f : 0.55f));
            }

            // Legend under the floor line.
            Vector3 nrm = new Vector3(0f, 0f, -1f);
            _shapes.Disc(new Vector3(-hw + 0.02f, -0.07f, 0f), nrm, 0.012f, Theme.Tracked, 14);
            _shapes.Arc(new Vector3(-hw + 0.30f, -0.07f, 0f), nrm, Vector3.up, 0.008f, 0.012f, 0f, 360f, Theme.Estimated, 8);

            // Height line.
            bool hasLine = lineHeight > 0f;
            float labelW = 0f;
            if (hasLine)
            {
                if (lineLocked)
                    _shapes.Rect(new Vector2(0f, lineHeight), new Vector2(PaneW + 0.10f, 0.005f), Theme.Accent);
                else
                {
                    int dashes = 22;
                    float seg = (PaneW + 0.10f) / dashes;
                    for (int i = 0; i < dashes; i += 2)
                        _shapes.Rect(new Vector2(-hw - 0.05f + seg * (i + 0.5f), lineHeight), new Vector2(seg, 0.005f), Theme.Accent);
                }
                _lineLabel.SetActive(true);
                _lineLabel.SetText(lineText);
                labelW = _lineLabel.Width;
                float cx = hw + 0.075f + (labelW + 0.03f) * 0.5f;
                _shapes.RoundRect(new Vector2(cx, lineHeight), new Vector2(labelW + 0.036f, 0.046f), 0.012f, Theme.Card, 5);
                _lineLabel.Place(_m + _r * (hw + 0.092f) + Vector3.up * lineHeight, paneRot);
            }
            else _lineLabel.SetActive(false);
            _shapes.End();

            for (int i = 0; i < _ruler.Length; i++)
                _ruler[i].Place(_m + _r * (-hw + 0.075f) + Vector3.up * (i * 0.5f), paneRot);
            _legTracked.Place(_m + _r * (-hw + 0.045f) + Vector3.down * 0.07f, paneRot);
            _legEstimated.Place(_m + _r * (-hw + 0.325f) + Vector3.down * 0.07f, paneRot);

            DrawFigure(b, floorY, estHeight);
        }

        void DrawFigure(BodyPose b, float floorY, float ht)
        {
            _figure.Begin();
            Vector3 eye = b.Head;
            Vector3 up = Vector3.up;

            // Body faces roughly where the head faces, smoothed so the torso does not twitch.
            Vector3 hf = b.HeadRot * Vector3.forward; hf.y = 0f;
            if (hf.sqrMagnitude > 0.01f)
            {
                float yaw = Mathf.Atan2(hf.x, hf.z) * Mathf.Rad2Deg;
                _bodyYaw = _yawSet ? Mathf.LerpAngle(_bodyYaw, yaw, 0.04f) : yaw;
                _yawSet = true;
            }
            Vector3 bf = Quaternion.Euler(0f, _bodyYaw, 0f) * Vector3.forward;
            Vector3 right = Vector3.Cross(up, bf);
            float s = ht / 1.75f;

            Vector3 headC = b.Head + up * (0.03f * s);
            Vector3 neck = b.Head - up * (0.15f * s);
            Vector3 shMid = neck - up * (0.03f * s);
            Vector3 shL = shMid - right * (0.19f * s), shR = shMid + right * (0.19f * s);
            Vector3 pelvis = shMid - up * (0.288f * ht);
            Vector3 hipL = pelvis - right * (0.085f * s), hipR = pelvis + right * (0.085f * s);

            Color est = Theme.Estimated;
            float w = 0.010f, dash = 0.03f, gap = 0.018f;

            Seg(headC - up * (0.095f * s), shMid, w, est, eye, dash, gap);
            Seg(shL, shR, w, est, eye, dash, gap);
            Seg(shMid, pelvis, w, est, eye, dash, gap);
            Seg(hipL, hipR, w, est, eye, dash, gap);

            Arm(shL, b.LeftTracked, b.LeftHand, -right, bf, ht, eye, est, w, dash, gap);
            Arm(shR, b.RightTracked, b.RightHand, right, bf, ht, eye, est, w, dash, gap);

            Leg(hipL, -right, bf, floorY, ht, s, eye, est, w, dash, gap);
            Leg(hipR, right, bf, floorY, ht, s, eye, est, w, dash, gap);

            // Tracked parts, drawn last so they sit on top.
            Vector3 hp = Reflect(headC);
            Vector3 hn = (eye - hp).normalized;
            _figure.Disc(hp, hn, 0.095f * s, Theme.With(Theme.Tracked, 0.16f), 28);
            _figure.Arc(hp, hn, up, 0.089f * s, 0.095f * s, 0f, 360f, Theme.Tracked, 12);
            if (b.LeftTracked) Hand(b.LeftHand, eye);
            if (b.RightTracked) Hand(b.RightHand, eye);
            _figure.End();
        }

        void Hand(Vector3 p, Vector3 eye)
        {
            Vector3 rp = Reflect(p);
            _figure.Disc(rp, (eye - rp).normalized, 0.032f, Theme.Tracked, 16);
        }

        void Seg(Vector3 a, Vector3 b, float w, Color c, Vector3 eye, float dash, float gap)
        {
            _figure.Dashed(Reflect(a), Reflect(b), w, c, eye, dash, gap);
        }

        void Arm(Vector3 shoulder, bool tracked, Vector3 hand, Vector3 outward, Vector3 bf, float ht, Vector3 eye, Color c, float w, float dash, float gap)
        {
            if (!tracked) return;
            Vector3 pole = (Vector3.down + outward * 0.6f - bf * 0.4f).normalized;
            Vector3 elbow = TwoBone(shoulder, hand, ht * 0.186f, ht * 0.22f, pole);
            Seg(shoulder, elbow, w, c, eye, dash, gap);
            Seg(elbow, hand, w, c, eye, dash, gap);
        }

        void Leg(Vector3 hip, Vector3 outward, Vector3 bf, float floorY, float ht, float s, Vector3 eye, Color c, float w, float dash, float gap)
        {
            Vector3 foot = new Vector3(hip.x, floorY, hip.z) + outward * (0.02f * s);
            Vector3 knee = TwoBone(hip, foot, ht * 0.245f, ht * 0.285f, bf);
            Seg(hip, knee, w, c, eye, dash, gap);
            Seg(knee, foot, w, c, eye, dash, gap);
            Seg(foot, foot + bf * (0.11f * s), w, c, eye, dash * 0.6f, gap * 0.6f);
        }

        static Vector3 TwoBone(Vector3 root, Vector3 target, float l1, float l2, Vector3 pole)
        {
            Vector3 d = target - root;
            float dist = d.magnitude;
            if (dist < 1e-4f) return root + pole.normalized * l1;
            Vector3 dir = d / dist;
            if (dist >= l1 + l2 - 1e-3f) return root + dir * l1;
            float a = (l1 * l1 - l2 * l2 + dist * dist) / (2f * dist);
            float h = Mathf.Sqrt(Mathf.Max(l1 * l1 - a * a, 0f));
            Vector3 perp = pole - dir * Vector3.Dot(pole, dir);
            perp = perp.sqrMagnitude < 1e-6f ? Vector3.Cross(dir, Vector3.right) : perp.normalized;
            return root + dir * a + perp * h;
        }
    }
}
