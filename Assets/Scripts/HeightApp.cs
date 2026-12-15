using UnityEngine;

namespace QuestHeight
{
    // Whole app in one component. Builds the camera rig with passthrough, then runs a short flow:
    // Intro -> Floor (controller flat on the floor) -> Head (controller flat on the head) -> Result.
    public sealed class HeightApp : MonoBehaviour
    {
        OVRManager _manager;
        OVRCameraRig _rig;
        PanelView _panel;
        MirrorView _mirror;
        DynamicLayer _ring;
        AudioSource _audio;
        AudioClip _tone1, _tone2;

        Phase _phase = Phase.Intro;
        OVRInput.Controller _hand = OVRInput.Controller.RTouch;
        readonly HoldDetector _hold = new HoldDetector();

        float _floorY, _headY, _height, _eyeAtCapture;
        bool _floorSaved;
        float _savedTimer = -1f;
        string _note = "";
        float _mirrorFade;
        float _ringAlpha;
        int _frames;
        bool _originReapplied;
        int _recenterFrames;
        float _farTimer;
        Vector3 _floorUp = Vector3.up;

        void Awake()
        {
            Application.targetFrameRate = 72;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            BuildRig();
            if (OVRManager.display != null) OVRManager.display.RecenteredPose += OnRecentered;
            _panel = new PanelView(transform);
            _mirror = new MirrorView(transform);
            _ring = new DynamicLayer(transform, "ControllerRing", 5);
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 0f;
            _audio.playOnAwake = false;
            _tone1 = MakeTone(new[] { 740f }, 0.10f);
            _tone2 = MakeTone(new[] { 880f, 1320f }, 0.10f);
        }

        void OnDestroy() { if (OVRManager.display != null) OVRManager.display.RecenteredPose -= OnRecentered; }

        void BuildRig()
        {
            var rigGo = new GameObject("OVRCameraRig");
            _manager = rigGo.AddComponent<OVRManager>();
            _manager.isInsightPassthroughEnabled = true;
            _manager.trackingOriginType = OVRManager.TrackingOrigin.FloorLevel;
            _rig = rigGo.AddComponent<OVRCameraRig>();
            rigGo.AddComponent<OVRPassthroughLayer>();
            foreach (var cam in rigGo.GetComponentsInChildren<Camera>(true))
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 50f;
            }
        }

        // ---- Input helpers -------------------------------------------------------------------

        bool Tracked(OVRInput.Controller c)
        {
            return OVRInput.GetControllerPositionTracked(c) && OVRInput.GetControllerOrientationTracked(c);
        }

        Vector3 Pos(OVRInput.Controller c)
        {
            return _rig.trackingSpace.TransformPoint(OVRInput.GetLocalControllerPosition(c));
        }

        Quaternion Rot(OVRInput.Controller c)
        {
            return _rig.trackingSpace.rotation * OVRInput.GetLocalControllerRotation(c);
        }

        // Midpoint between the two eyes. The centre-eye anchor can sit on one eye on some setups.
        Vector3 EyeCentre()
        {
            var l = _rig.leftEyeAnchor; var r = _rig.rightEyeAnchor;
            if (l != null && r != null && (l.position - r.position).sqrMagnitude > 0.0009f)
                return (l.position + r.position) * 0.5f;
            return _rig.centerEyeAnchor.position;
        }

        // ---- Frame ---------------------------------------------------------------------------

        void LateUpdate()
        {
            if (_rig == null || _rig.centerEyeAnchor == null) return;
            _frames++;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            if (!_originReapplied && _frames > 60)
            {
                _manager.trackingOriginType = OVRManager.TrackingOrigin.FloorLevel;
                _originReapplied = true;
            }

            Vector3 head = EyeCentre();
            Quaternion headRot = _rig.centerEyeAnchor.rotation;
            Vector3 handPos = Pos(_hand);
            Quaternion handRot = Rot(_hand);
            bool handTracked = Tracked(_hand);

            string gateHint = null;
            switch (_phase)
            {
                case Phase.Intro: UpdateIntro(); break;
                case Phase.Floor: gateHint = UpdateFloor(dt, head, handPos, handRot, handTracked); break;
                case Phase.Head: gateHint = UpdateHead(dt, head, handPos, handRot, handTracked); break;
                case Phase.Result: UpdateResult(); break;
            }

            // Panel
            _panel.Follow(head, headRot, dt);
            _panel.Draw(BuildPanelState(gateHint), dt);

            // Mirror
            bool showMirror = _phase != Phase.Intro;
            _mirrorFade = Ease.Follow(_mirrorFade, showMirror ? 1f : 0f, 0.35f, dt);
            KeepMirrorInFront(head, headRot, dt);
            DrawMirror(head, headRot, handPos);

            // Ring around the controller
            DrawControllerRing(head, handPos, dt);
        }

        // Puts the mirror in front of the user again after a re-centre, or when it ends up behind
        // or far from them. Waits half a second so a quick head turn does not move it.
        void KeepMirrorInFront(Vector3 head, Quaternion headRot, float dt)
        {
            if (!_mirror.Placed) { if (_frames > 20) _mirror.Place(head, headRot, 0f); return; }
            if (_recenterFrames > 0 && --_recenterFrames == 0) { _mirror.Place(head, headRot, 0f); _farTimer = 0f; return; }
            Vector3 d = _mirror.Center - head; d.y = 0f;
            float dist = d.magnitude;
            Vector3 fwd = _mirror.Forward;
            bool bad = dist < 0.5f || dist > 3.2f || Vector3.Dot(d.normalized, fwd) < 0.5f;
            _farTimer = bad ? _farTimer + dt : 0f;
            if (_farTimer > 0.5f) { _mirror.Place(head, headRot, 0f); _farTimer = 0f; }
        }

        void OnRecentered() { _recenterFrames = 4; }

        void UpdateIntro()
        {
            if (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch)) BeginFloor(OVRInput.Controller.RTouch);
            else if (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch)) BeginFloor(OVRInput.Controller.LTouch);
        }

        void BeginFloor(OVRInput.Controller hand)
        {
            _hand = hand;
            _phase = Phase.Floor;
            _floorSaved = false; _savedTimer = -1f; _note = "";
            _hold.Reset();
            ConfigureHold(false);
            _mirror.Place(EyeCentre(), _rig.centerEyeAnchor.rotation, 0f);
        }

        void ConfigureHold(bool head)
        {
            _hold.MaxSpeed = head ? 0.05f : 0.03f;
            _hold.MaxRange = head ? 0.03f : 0.015f;
            _hold.MaxTiltDeg = 8f;
            _hold.TiltChangeDeg = head ? 3f : 2.5f;
            _hold.RequireFlat = head;              // the floor does the levelling on the floor step
            _hold.FlatUp = _floorUp;
        }

        string UpdateFloor(float dt, Vector3 head, Vector3 pos, Quaternion rot, bool tracked)
        {
            if (_savedTimer >= 0f)
            {
                _savedTimer += dt;
                if (_savedTimer > 0.9f)
                {
                    _phase = Phase.Head; _savedTimer = -1f; _hold.Reset(); ConfigureHold(true);
                }
                return null;
            }
            if (tracked && pos.y > head.y - 0.6f)
            {
                _hold.Reset();
                return "Lower it to the floor";
            }
            _hold.Update(dt, pos, rot, tracked);
            if (_hold.Completed)
            {
                _floorY = _hold.Value; _floorUp = _hold.MeanUp; _floorSaved = true; _savedTimer = 0f;
                Confirm(_tone1);
            }
            return null;
        }

        string UpdateHead(float dt, Vector3 head, Vector3 pos, Quaternion rot, bool tracked)
        {
            if (_savedTimer >= 0f)
            {
                _savedTimer += dt;
                if (_savedTimer > 0.9f) { _phase = Phase.Result; _savedTimer = -1f; }
                return null;
            }
            float horizontal = new Vector2(pos.x - head.x, pos.z - head.z).magnitude;
            if (tracked && (pos.y < head.y + 0.03f || horizontal > 0.25f))
            {
                _hold.Reset();
                return "Lift it to the top of your head";
            }
            _hold.Update(dt, pos, rot, tracked);
            if (_hold.Completed)
            {
                _headY = _hold.Value;
                float h = HeightMath.Height(_floorY, _headY);
                if (!HeightMath.Plausible(h))
                {
                    _note = "That reading looks off. Try again.";
                    _hold.Reset();
                    return null;
                }
                _height = h;
                _eyeAtCapture = head.y - _floorY;
                float ratio = _eyeAtCapture / _height;
                _note = (ratio < 0.88f || ratio > 0.97f) ? "Headset eye height disagrees. Check your posture." : "";
                _savedTimer = 0f;
                Confirm(_tone2);
            }
            return null;
        }

        void UpdateResult()
        {
            if (OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.Touch)) BeginFloor(_hand);
        }

        // ---- Panel and mirror state -----------------------------------------------------------

        PanelState BuildPanelState(string gateHint)
        {
            var s = new PanelState { Phase = _phase, Reason = _hold.Reason };
            s.TiltFrontBack = _hold.TiltFrontBack;
            s.TiltLeftRight = _hold.TiltLeftRight;
            s.TiltTolerance = _hold.MaxTiltDeg;
            s.Progress = _hold.Progress01;
            s.Debug = string.Format("pitch {0:0.0}  roll {1:0.0}  speed {2:0.0} cm/s  {3}", _hold.TiltFrontBack, _hold.TiltLeftRight, Mathf.Min(_hold.Speed, 99f) * 100f, _hold.Reason);
            s.Saved = _savedTimer >= 0f;
            switch (_phase)
            {
                case Phase.Intro:
                    s.StepLabel = "Height";
                    s.Title = "Measure your height";
                    s.Hint = "Press the trigger on the\ncontroller you will use";
                    s.Note = "Floor first, then the top of your head";
                    break;
                case Phase.Floor:
                    s.StepLabel = "Step 1 of 2";
                    s.Title = "Place the controller\nflat on the floor";
                    s.ShowGauge = true; s.ShowBars = false; s.StepNumber = 1;
                    s.Hint = s.Saved ? "Saved" : (gateHint ?? HintFor());
                    break;
                case Phase.Head:
                    s.StepLabel = "Step 2 of 2";
                    s.Title = "Hold it flat on\ntop of your head";
                    s.ShowGauge = true; s.ShowBars = true; s.StepNumber = 2;
                    s.Hint = s.Saved ? "Saved" : (gateHint ?? HintFor());
                    s.Note = s.Saved ? "" : _note;
                    break;
                case Phase.Result:
                    s.StepLabel = "Result";
                    s.Title = "Your height";
                    s.Centimeters = HeightMath.Centimeters(_height);
                    s.FeetInches = HeightMath.FeetInches(_height);
                    s.Note = _note;
                    s.KeyLetter = _hand == OVRInput.Controller.LTouch ? "X" : "A";
                    s.KeyText = "Measure again";
                    break;
            }
            return s;
        }

        string HintFor()
        {
            switch (_hold.Reason)
            {
                case HoldReason.NotTracked: return "Keep it in view of the headset";
                case HoldReason.SideUp: return "Buttons face up";
                case HoldReason.Tilted:
                    if (Mathf.Abs(_hold.TiltFrontBack) >= Mathf.Abs(_hold.TiltLeftRight))
                        return _hold.TiltFrontBack > 0f ? "Lower the front" : "Lower the back";
                    return _hold.TiltLeftRight > 0f ? "Lower the right side" : "Lower the left side";
                case HoldReason.Holding:
                    if (_hold.TiltDeg > 2f)
                    {
                        if (Mathf.Abs(_hold.TiltFrontBack) >= Mathf.Abs(_hold.TiltLeftRight))
                            return _hold.TiltFrontBack > 0f ? "Almost. Lower the front" : "Almost. Lower the back";
                        return _hold.TiltLeftRight > 0f ? "Almost. Lower the right side" : "Almost. Lower the left side";
                    }
                    return "Hold still";
                default: return "Hold still";
            }
        }

        void DrawMirror(Vector3 head, Quaternion headRot, Vector3 handPos)
        {
            if (!_mirror.Placed) return;
            var b = new BodyPose
            {
                Head = head, HeadRot = headRot,
                LeftTracked = Tracked(OVRInput.Controller.LTouch),
                RightTracked = Tracked(OVRInput.Controller.RTouch),
                LeftHand = Pos(OVRInput.Controller.LTouch),
                RightHand = Pos(OVRInput.Controller.RTouch)
            };
            float floor = _floorSaved ? _floorY : 0f;
            float est = _phase == Phase.Result ? _height : Mathf.Clamp((head.y - floor) / 0.936f, 1.2f, 2.2f);

            float line = -1f; bool locked = false; string text = "";
            if (_phase == Phase.Result || (_phase == Phase.Head && _savedTimer >= 0f))
            {
                line = _height; locked = true; text = HeightMath.Centimeters(_height) + " cm";
            }
            else if (_phase == Phase.Head && _floorSaved && Tracked(_hand) && handPos.y > floor + 1.0f)
            {
                line = handPos.y - floor; text = HeightMath.Centimeters(line) + " cm";
            }
            _mirror.Draw(b, floor, est, line, locked, text, _mirrorFade, Time.unscaledDeltaTime);
        }

        void DrawControllerRing(Vector3 head, Vector3 pos, float dt)
        {
            bool active = (_phase == Phase.Floor || _phase == Phase.Head)
                && (_hold.Reason == HoldReason.Holding || _hold.Progress01 > 0f || _savedTimer >= 0f);
            _ringAlpha = Ease.Follow(_ringAlpha, active ? 1f : 0f, Theme.Fast, dt);
            _ring.Begin();
            if (_ringAlpha > 0.01f)
            {
                Vector3 n = (head - pos).normalized;
                float p = _savedTimer >= 0f ? 1f : _hold.Progress01;
                Color track = Theme.With(Theme.Text, 0.30f * _ringAlpha);
                Color fill = Theme.With(Theme.Accent, _ringAlpha);
                _ring.Arc(pos, n, Vector3.up, 0.078f, 0.084f, 0f, 360f, track, 16);
                if (p > 0.001f) _ring.Arc(pos, n, Vector3.up, 0.076f, 0.087f, 0f, 360f * p, fill, 16);
            }
            _ring.End();
        }

        // ---- Feedback ------------------------------------------------------------------------

        void Confirm(AudioClip clip)
        {
            _audio.PlayOneShot(clip, 0.6f);
            OVRInput.SetControllerVibration(1f, 0.5f, _hand);
            Invoke(nameof(StopHaptic), 0.08f);
        }

        void StopHaptic() { OVRInput.SetControllerVibration(0f, 0f, _hand); }

        static AudioClip MakeTone(float[] freqs, float each)
        {
            int rate = 44100;
            int per = Mathf.RoundToInt(rate * each);
            var data = new float[per * freqs.Length];
            for (int n = 0; n < freqs.Length; n++)
                for (int i = 0; i < per; i++)
                {
                    float t = (float)i / rate;
                    float env = Mathf.Clamp01(i / 300f) * Mathf.Exp(-t * 18f);
                    data[n * per + i] = Mathf.Sin(2f * Mathf.PI * freqs[n] * t) * env * 0.5f;
                }
            var clip = AudioClip.Create("tone", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
