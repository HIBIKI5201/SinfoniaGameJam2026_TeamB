using UnityEngine;
using Yamamoto.Integration;

namespace Yamamoto.Player
{
    /// <summary>判定後にカメラ前の透明な板へ境界と進路を描く。共有Rendererの設定は不要。</summary>
    [DefaultExecutionOrder(220)]
    [RequireComponent(typeof(MiasmaDetector))]
    [DisallowMultipleComponent]
    public sealed class MiasmaRenderer : MonoBehaviour
    {
        [SerializeField] private Shader _shader;
        [SerializeField] private MiasmaSettings _mist;
        [SerializeField] private CanteraIndicatorSettings _indicator;
        public MiasmaSettings Mist => _mist;
        public CanteraIndicatorSettings Indicator => _indicator;
        public Vector4 Warning { get; private set; }
        internal Vector3 DebugLines { get; set; }
        /// <summary>カンテラの金の輪の現れ具合（0〜1）。明滅は含まない。</summary>
        internal float RingVisibility => _aura != null ? _aura.Visibility : 0f;
        /// <summary>灯のまわりの表示を出しているか。カンテラの後ろの円も、これを見て輪や矢印と一緒に出入りする。</summary>
        internal bool LampShown => _lampDrawn && (_detector.Running || KeepLamp);
        /// <summary>場外の判定が止まっていても、灯のまわりの表示だけを残す。奉納の演出で使い、終わったらfalseに戻す。</summary>
        internal bool KeepLamp { get; set; }
        /// <summary>設定がOFFでも進路のキーを出す。進路の練習中だけ使い、設定の保存値は変えない。</summary>
        internal bool ForceRouteKeys { get; set; }

        private CameraController _view;
        private DivineEyeController _eye;
        private MiasmaDetector _detector;
        private CanteraController _lamp;
        private MeshRenderer _panel;
        private Mesh _mesh;
        private Material _material;
        private ParticleSystem _lights;
        private CanteraAura _aura, _outer;
        private DirectionVfx _directions;
        private RouteKeyLabels _keys;
        private GravityController _gravity;
        private BoxCollider2D _player;
        private PlayerDamageVfx _damage;
        private PlayerMovementInput _controls;
        private float _confirmed, _blink, _flow, _edgeFlow, _ghostFlow, _emission;
        private uint _sequence;
        private bool _lampDrawn; // 最後に描いたとき、輪と矢印を出していたか
        // 灯のまわりの表示だけを残すときに消す、シェーダーの値
        private static readonly string[] AreaParts = { "_EdgeOpacity", "_EdgeFog", "_GhostFog", "_Warning", "_Plan", "_Damage", "_Hero" };

        private void Awake()
        {
            _view = GetComponent<CameraController>();
            _detector = GetComponent<MiasmaDetector>();
            _mist = Instantiate(_mist);
            _indicator = Instantiate(_indicator);
            _aura = new CanteraAura(transform, _indicator);
            _outer = new CanteraAura(transform, _indicator, true);
            _material = new Material(_shader);
            _directions = new DirectionVfx(_material, _indicator);
            _keys = new RouteKeyLabels(transform, _indicator);
            _mesh = new Mesh
            {
                name = "Activity area",
                vertices = new[] { new Vector3(-1,-1), new Vector3(1,-1), new Vector3(1,1), new Vector3(-1,1) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up },
                triangles = new[] { 0,2,1, 0,3,2 }
            };
            var quad = new GameObject("Activity area", typeof(MeshFilter), typeof(MeshRenderer));
            quad.transform.SetParent(transform, false);
            quad.transform.localPosition = Vector3.forward;
            quad.GetComponent<MeshFilter>().sharedMesh = _mesh;
            _panel = quad.GetComponent<MeshRenderer>();
            _panel.sharedMaterial = _material;
            _panel.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _panel.receiveShadows = false;
            _panel.sortingOrder = 20;
            _panel.enabled = false;

            _lights = new GameObject("Divine motes").AddComponent<ParticleSystem>();
            _lights.transform.SetParent(transform, false);
            _lights.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _lights.main;
            main.playOnAwake = false;
            main.maxParticles = 256;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = _lights.emission;
            emission.enabled = false;
            var shape = _lights.shape;
            shape.enabled = false;
            var fade = _lights.sizeOverLifetime;
            fade.enabled = true;
            fade.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
            _lights.GetComponent<ParticleSystemRenderer>().sortingOrder = 12;
        }

        internal void Bind(DivineEyeController eye, CanteraController lamp)
        {
            Detach();
            _eye = eye;
            _lamp = lamp;
            _directions.Clear(_eye != null ? _eye.DirectionChanges : 0);
            if (_eye == null) return;
            _eye.OnDivineEyeStateChanged += Blink;
            _eye.DirectionConfirmed += Confirm;
            _gravity = eye.GetComponent<GravityController>();
            _player = eye.GetComponent<BoxCollider2D>();
            _damage = eye.GetComponent<PlayerDamageVfx>();
            _controls = eye.GetComponent<PlayerMovementInput>();
            _gravity.TurnStarted += _directions.Turn;
            var shared = _eye.GetComponentInChildren<SpriteRenderer>().sharedMaterial;
            _lights.GetComponent<ParticleSystemRenderer>().sharedMaterial = shared;
            _aura.Bind(shared);
            _outer.Bind(shared);
        }

        private void Detach()
        {
            if (_gravity != null) _gravity.TurnStarted -= _directions.Turn;
            if (_eye == null) return;
            _eye.OnDivineEyeStateChanged -= Blink;
            _eye.DirectionConfirmed -= Confirm;
        }

        private void Blink(bool active)
        {
            _blink = _indicator.lampSeconds;
            if (!active) ClearLights();
            else _emission = 1;
        }

        private void Confirm(Vector2 direction)
        {
            _confirmed = _indicator.flashSeconds;
            _directions.Confirm(direction, _eye.DirectionChanges);
        }

        private void ClearLights()
        {
            if (_lights != null) _lights.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _emission = 0;
        }

        internal void ClearEffects()
        {
            if (_panel != null) _panel.enabled = false;
            ClearLights();
            _blink = _confirmed = _flow = _edgeFlow = _ghostFlow = 0;
            _sequence = 0;
            _aura?.Clear();
            _outer?.Clear();
            _directions?.Clear(_eye != null ? _eye.DirectionChanges : 0);
            _keys?.Hide();
            Warning = Vector4.zero;
        }

        private void Emit(float dt)
        {
            if (!_lights.isPlaying) _lights.Play();
            _emission += dt * _indicator.particlesPerSecond;
            while (_emission >= 1f)
            {
                _emission--;
                // 黄金角で散らし、射撃や敵の乱数列を変えない。
                float angle = ++_sequence * 2.399963f;
                Vector2 at = _detector.PlayerCenter + _view.ScreenAxes.ScreenToWorld(
                    new Vector2(Mathf.Cos(angle), Mathf.Sin(3 * angle)) * _indicator.spread);
                _lights.Emit(new ParticleSystem.EmitParams
                {
                    startColor = (_sequence & 1) == 0 ? _indicator.first : _indicator.second,
                    position = at,
                    velocity = _view.ScreenAxes.UpDirection * _indicator.rise,
                    startSize = _indicator.particleSize,
                    startLifetime = _indicator.lifetime
                }, 1);
            }
        }

        // 試練でまだ解禁していない能力の輪と矢印は描かない。本編ではGateがないので、いつも描く。
        private bool Shows(PlayerAbility ability) =>
            _controls == null || _controls.Gate == null || _controls.Gate.Allows(ability);

        // 選べない間は隠す。ポーズ中は下の描画が止まるので、その前に呼ぶ。
        private void DrawRouteKeys()
        {
            bool wanted = GameOptions.ShowRouteKeys || ForceRouteKeys;
            if (wanted && _eye.CanSelectRoute && Shows(PlayerAbility.Route))
                _keys.Draw(_view.ScreenAxes, _lamp.MoveDirection, _eye.RoutePreview, _view.CurrentOrthographicSize / 540f);
            else _keys.Hide();
        }

        private static Vector2 Axis(float angle)
        {
            float rad = angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        }

        private Vector4 Strength(ActivityFrame frame)
        {
            var area = frame.Current;
            float x = area.Width * _mist.warningFraction, y = area.Height * _mist.warningFraction;
            Vector4 d = _detector.Distances;
            var result = new Vector4(Mathf.Clamp01(1-d.x/x), Mathf.Clamp01(1-d.y/x),
                Mathf.Clamp01(1-d.z/y), Mathf.Clamp01(1-d.w/y));
            if (!_detector.DangerAfterTurn) return result;

            // 完了時に越える辺の外向き法線を現在の画面へ投影。斜めなら両辺に予告。
            Vector4 future = frame.Target.Margins(_detector.PlayerCenter);
            Vector2 side = Axis(frame.Target.RotationAngle - area.RotationAngle);
            for (int i = 0; i < 4; i++)
            {
                if (future[i] >= 0) continue;
                Vector2 normal = i < 2 ? side : new Vector2(-side.y, side.x);
                if ((i & 1) == 0) normal = -normal;
                if (Mathf.Abs(normal.x) > 0.38f) result[normal.x > 0 ? 1 : 0] = 1;
                if (Mathf.Abs(normal.y) > 0.38f) result[normal.y > 0 ? 3 : 2] = 1;
            }
            return result;
        }

        private void SetTint(string property, Color color, float amount)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.linear;
            _material.SetVector(property, new Vector4(color.r, color.g, color.b, amount));
        }

        // 危険警告とは別に、回転後の画面基準の距離だけで各辺の濃さを決める。
        private void DrawEdgeFog(SafeArea area, float dt, bool shrunk)
        {
            // 縮んでいる間は枠の外を霧で覆うので、画面端の霧は重ねない。
            if (!_mist.edgeFogEnabled || _eye.IsDivineEyeActive || _view.Zoom > 1f || shrunk)
            {
                _material.SetVector("_EdgeOpacity", Vector4.zero);
                _material.SetVector("_EdgeFog", Vector4.zero);
                return;
            }

            float range = Mathf.Max(0.01f, _mist.edgeFogApproach);
            float x = area.Width * range, y = area.Height * range;
            float normal = _mist.edgeFogOpacity;
            float peak = Mathf.Max(normal, _mist.edgeFogMaxOpacity);
            Vector4 d = _detector.Distances; // 左・右・下・上
            _material.SetVector("_EdgeOpacity", new Vector4(
                Mathf.SmoothStep(peak, normal, d.x / x), Mathf.SmoothStep(peak, normal, d.y / x),
                Mathf.SmoothStep(peak, normal, d.z / y), Mathf.SmoothStep(peak, normal, d.w / y)));
            _edgeFlow += dt * _mist.edgeFogSpeed;
            _material.SetVector("_EdgeWave", new Vector4(_edgeFlow, _mist.edgeFogStrength, peak, 0));
            SetTint("_EdgeFog", _mist.edgeFogColor, _mist.edgeFogWidth);
        }

        // 憑依中は、判定に使った枠の外側の全体を、画面の端ほど濃い瘴気で覆う。枠の大きさは _Area と共通。
        private void DrawGhostFog(float dt, bool shrunk)
        {
            if (!shrunk)
            {
                _material.SetVector("_GhostFog", Vector4.zero);
                return;
            }
            _ghostFlow += dt * _mist.ghostSpeed;
            float zoom = _view.Zoom;
            float rate = Mathf.Lerp(1f, _mist.ghostEyeRate, Mathf.InverseLerp(1f, _eye.Settings.zoomFactor, zoom));
            // 画面の端は、枠の中心から見て「枠の大きさの何倍」の所にあるか。神の目では遠くなる。
            float edge = zoom / SafeAreaProvider.GhostScale;
            _material.SetVector("_GhostFog", new Vector4(_mist.ghostInner * rate, _mist.ghostOuter * rate,
                Mathf.Max(0.01f, edge - 1f), _ghostFlow));
            SetTint("_GhostMist", _mist.ghostMist, 1f);
        }

        private void LateUpdate()
        {
            bool watching = _detector.Running;
            if ((!watching && !KeepLamp) || _eye == null || _lamp == null || !_lamp.IsInitialized)
            {
                _lampDrawn = false;
                if (_panel.enabled) ClearEffects();
                return;
            }
            DrawRouteKeys();
            if (_panel.enabled && !_eye.ViewMoves) return;
            var frame = _detector.Frame;
            if (frame.Current.Height <= 0) return;
            _panel.enabled = true;
            bool active = _eye.IsDivineEyeActive;
            float dt = active ? Time.unscaledDeltaTime : Time.deltaTime;
            if (active && dt > 0) Emit(dt);
            _flow += dt * _mist.flow;
            float size = _view.CurrentOrthographicSize;
            _panel.transform.localScale = new Vector3(size * CameraController.GameAspect, size, 1);
            DrawLamp(size, active, dt);
            if (watching) DrawArea(frame, size, dt);
            else HideArea();
            _material.SetVector("_DebugLines", DebugLines);
            _confirmed = Mathf.Max(0, _confirmed - dt);
            _blink = Mathf.Max(0, _blink - dt);
        }

        // 灯のまわりの輪と矢印。
        private void DrawLamp(float size, bool active, float dt)
        {
            bool showRoute = Shows(PlayerAbility.Route);
            _lampDrawn = showRoute;
            // 演出で残している間は、進路の待ち時間の途中でも金の輪を見せる。
            bool ready = _eye.DirectionReady || !_detector.Running;
            _aura.Tick(_lamp.transform.position, size / 540f, showRoute && ready, dt);
            _material.SetVector("_Options", new Vector4(_indicator.optionSize,
                _indicator.optionOpacity * _aura.OptionVisibility, _indicator.auraRadius, _indicator.auraWidth));
            SetTint("_Halo", _indicator.auraColor, _aura.RingOpacity);
            _material.SetFloat("_Recovery", _aura.Pulse);
            _outer.Tick(_lamp.transform.position, size / 540f, Shows(PlayerAbility.Gravity) && _eye.GravityReady, dt);
            SetTint("_Violet", _indicator.gravityColor, _outer.RingOpacity);
            _material.SetVector("_Outer", new Vector4(_indicator.gravityRadius, _indicator.gravityWidth, _outer.Pulse, 0));
            var axes = _view.ScreenAxes;
            // 選んだ進路があれば、今見ている地形に対してその通路を示す。
            Vector2 route = _eye.PlannedRoute;
            Vector2 dir = route != Vector2.zero ? route : _lamp.MoveDirection;
            _material.SetVector("_Arrow", new Vector4(Vector2.Dot(dir, axes.RightDirection),
                Vector2.Dot(dir, axes.UpDirection), _indicator.offset, active ? _indicator.enlargedSize : _indicator.size));
            _material.SetVector("_Pulse", new Vector4(_confirmed / Mathf.Max(0.001f, _indicator.flashSeconds),
                _blink / Mathf.Max(0.001f, _indicator.lampSeconds), _mist.warningOpacity, _mist.glow));
            // 色は灯の明滅にも使うので、隠すときは矢印の濃さだけを0にする。
            float arrowOpacity = active ? _indicator.enlargedOpacity : _indicator.opacity;
            SetTint("_Gold", _indicator.gold, showRoute ? arrowOpacity : 0f);
        }

        // 瘴気の境界と警告、重力の予約、進路と重力を変えた合図、被弾の光。判定の枠とシスターの位置を使う。
        private void DrawArea(ActivityFrame frame, float size, float dt)
        {
            float scale = 270f / size;
            var area = frame.Current;
            Vector2 previous = Axis(area.RotationAngle - frame.Previous.RotationAngle);
            Vector2 target = Axis(area.RotationAngle - frame.Target.RotationAngle);
            Warning = Strength(frame);
            // 判定に使った枠が通常視野より小さい＝幽霊が憑依中。
            bool shrunk = area.Height < _view.NormalArea.Height - 0.01f;
            DrawEdgeFog(area, dt, shrunk);
            DrawGhostFog(dt, shrunk);
            var axes = _view.ScreenAxes;
            // 紫は予約した重力の向き。金の矢印と同じく、今見ている地形に対して示す。
            Vector2 down = Quaternion.Euler(0, 0, 90f * _eye.PlannedTurns) * Vector2.down;
            Vector2 delta = _detector.PlayerCenter - (Vector2)_view.transform.position;
            Vector2 hero = new Vector2(Vector2.Dot(delta, axes.RightDirection), Vector2.Dot(delta, axes.UpDirection));
            hero *= 540f / size;
            _material.SetVector("_Plan", _eye.PlannedTurns == 0 ? Vector4.zero :
                new Vector4(hero.x, hero.y, down.x, down.y));
            _directions.Draw(axes, _detector.PlayerCenter - (Vector2)_view.transform.position,
                _player.size.y * Mathf.Abs(_player.transform.lossyScale.y), 540f / size);
            if (_damage != null)
            {
                Vector2 offset = _detector.PlayerCenter - (Vector2)_view.transform.position;
                Vector2 pos = new Vector2(Vector2.Dot(offset, axes.RightDirection), Vector2.Dot(offset, axes.UpDirection));
                _damage.Draw(_material, pos * (540f / size), 540f / size);
            }
            else
            {
                _material.SetVector("_Damage", Vector4.zero);
                _material.SetVector("_Hero", Vector4.zero);
            }
            _material.SetVector("_Area", new Vector4(area.Width * scale, area.Height * scale, _view.Zoom > 1 || shrunk ? 1 : 0, _flow));
            _material.SetVector("_Angles", new Vector4(previous.x, previous.y, target.x, target.y));
            _material.SetVector("_Warning", Warning);
            SetTint("_Mist", _mist.mist, _mist.darkness);
            SetTint("_Border", _mist.edge, _mist.thickness);
            SetTint("_Red", _mist.warning, 2 * _mist.warningFraction);
        }

        // 判定が止まっている間は枠が古いままなので、灯のまわり以外は出さない。
        private void HideArea()
        {
            Warning = Vector4.zero;
            _directions.Clear(_eye.DirectionChanges);
            foreach (string part in AreaParts) _material.SetVector(part, Vector4.zero);
            _material.SetVector("_Area", new Vector4(960f, 540f, 0f, _flow)); // 3つめの0で境界線を消す
        }

        private void OnDisable()
        {
            _lampDrawn = false;
            ClearEffects();
        }

        private void OnDestroy()
        {
            Detach();
            _keys.Dispose();
            Destroy(_material);
            Destroy(_mesh);
            Destroy(_mist);
            Destroy(_indicator);
        }
    }
}
