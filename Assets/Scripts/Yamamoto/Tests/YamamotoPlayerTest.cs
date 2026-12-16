#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using Yamamoto.Player;

// このシーンだけの検証器。入力結果を表示し、本編の移動やゲーム進行は実装しない。
public sealed class YamamotoPlayerTest : MonoBehaviour
{
    PlayerInputHandler input;
    PlayerDamageReceiver receiver;
    SoulManager souls;
    EnemyData enemy;
    Collider2D target, projectile;
    InputAction move;
    PlayerCommands commands;
    PlayerAxes axes;
    Vector2 scroll, point;
    bool ground, eye, previousShoot, dead;
    int jumps, shots, hits, lives, notices;
    string source, lastShot, lastHit;
    double until;

    void Start()
    {
        var cam = new GameObject("Test Camera").AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.045f,.075f,.12f);
        cam.cullingMask = 0;
        input = gameObject.AddComponent<PlayerInputHandler>();
        receiver = gameObject.AddComponent<PlayerDamageReceiver>();
        souls = gameObject.AddComponent<SoulManager>();
        enemy = new GameObject("Test Target").AddComponent<EnemyData>();
        target = enemy.gameObject.AddComponent<BoxCollider2D>();
        projectile = new GameObject("Test Shot").AddComponent<CircleCollider2D>();
        projectile.isTrigger = true;
        projectile.transform.position = Vector3.right * 10;
        ConnectMove();
        Restart();
    }

    // 共有設定を変更せず、既存の入力アクションを複製する。
    void ConnectMove()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:InputActionAsset", new[]{"Assets"}))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
            var action = asset?.FindAction("Player/Move");
            if (action == null) continue;
            move = action.Clone();
            source = path;
            break;
        }
        if (move == null)
        {
            source = "TEST bindings only (Player/Move missing)";
            move = new InputAction("Move", InputActionType.Value, expectedControlType:"Vector2");
            move.AddCompositeBinding("2DVector").With("Left","<Keyboard>/a")
                .With("Right","<Keyboard>/d").With("Up","<Keyboard>/w").With("Down","<Keyboard>/s");
        }
        var callback = new UnityEvent<InputEventContext>();
        callback.AddListener(input.ObserveMove);
        var entry = new InputEvent();
        SetField(entry,"_inputType",InputType.IsPressing);
        SetField(entry,"_inputEvent",callback);
        SetField(entry,"_action",move);
        SetField(gameObject.AddComponent<InputObserver>(),"_events",new List<InputEvent>{entry});
    }

    // InputObserverのInspector専用項目を検証時だけ配線。
    static void SetField(object owner, string name, object value)
    {
        var field = owner.GetType().GetField(name,BindingFlags.NonPublic | BindingFlags.Instance);
        if (field == null) throw new System.MissingFieldException(owner.GetType().Name,name);
        field.SetValue(owner,value);
    }

    void Restart()
    {
        ground = true;
        eye = previousShoot = dead = false;
        jumps = shots = hits = notices = 0;
        lives = 2;
        until = 0;
        lastShot = lastHit = "-";
        axes = new PlayerAxes(Vector2.down);
        scroll = Vector2.right;
        point = Vector2.zero;
        souls.Initialize(15);
        SetField(enemy,"_initialHP",100f);
        enemy.SetCurrentHP(100);
        receiver.BeginPlay(OnDamage,1f);
    }

    void OnDamage(PlayerDamageInfo info)
    {
        notices++;
        until = Time.timeAsDouble + 1;
        if (lives > 0) lives--;
        else { dead = true; receiver.EndPlay(); }
    }

    void LateUpdate()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.rKey.wasPressedThisFrame) Restart();
        if (kb.gKey.wasPressedThisFrame) ground = !ground;
        commands = input.Read(ground,eye,false);
        if (commands.ToggleEye) eye = !eye;
        if (commands.ScreenDirection != Vector2.zero)
        {
            scroll = axes.ScreenToWorld(commands.ScreenDirection);
            eye = false;
        }
        if (commands.QuarterTurns != 0)
        {
            Vector2 next = Quaternion.Euler(0,0,90 * commands.QuarterTurns) * (Vector3)axes.GravityDirection;
            axes = new PlayerAxes(next);
        }
        if (commands.Jump) jumps++;
        if (kb.pKey.wasPressedThisFrame) point = point == Vector2.zero ? Vector2.right * 12 : Vector2.zero;
        if (kb.bKey.wasPressedThisFrame) Fire(true);
        if (commands.Shoot && !previousShoot) Fire(false);
        previousShoot = commands.Shoot;
        if (kb.hKey.wasPressedThisFrame)
        {
            var hit = new PlayerDamageInfo(Vector2.left,false,0);
            bool first = receiver.TryTakeDamage(hit);
            bool second = receiver.TryTakeDamage(hit);
            lastHit = $"{first} / {second}";
        }
    }

    // 同一弾で同じ対象に2回通知。物理衝突ではなくAPIの重複防止を確認。
    void Fire(bool bullet)
    {
        projectile.tag = bullet ? "Bullet" : "Untagged";
        var shot = new SoulShot();
        bool paid = shot.TrySpend(souls,5,projectile);
        projectile.tag = "Untagged";
        if (!paid) { lastShot = bullet ? "Bullet rejected" : "Spend rejected"; return; }
        shots++;
        bool first = shot.TryHit(target,7,1f);
        bool second = shot.TryHit(target,7,1f);
        if (first) hits++;
        if (second) hits++;
        lastShot = $"{first} / {second}";
    }

    void OnGUI()
    {
        if (input == null) return;
        float scale = Mathf.Min(Screen.width/960f,Screen.height/540f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
        var style = new GUIStyle(GUI.skin.label){fontSize=19};
        void Row(int y,string value,bool accent=false)
        {
            GUI.color = accent ? new Color(.35f,.94f,.84f) : Color.white;
            GUI.Label(new Rect(26,y,920,32),value,style);
        }
        var area = new SafeArea(Vector2.zero,axes,5f,1.6f);
        Row(12,"PLAYER  /  S00      Manual check                                      R  Reset",true);
        Row(48,"A/D  Move      G  Ground/Air      W  Jump/Shoot      F  Eye + WASD      Q/E  Rotate");
        Row(80,$"Ground {ground}      Eye {eye}      Move {commands.Horizontal:F2}      Jumps {jumps}      Shoot held {commands.Shoot}");
        Row(124,"AXES      P  Switch probe between center and outside",true);
        Row(155,$"Gravity {axes.GravityDirection:F1}      Scroll {scroll:F1}      Inside {area.ContainsPoint(point)}");
        Row(201,"SHOT      Air + W  One test per press      B  Try Bullet tag      Cost 5 / Damage 7",true);
        Row(232,$"Souls {souls.CurrentSoul}      HP {enemy.CurrentHP}      Shots {shots}      Hits {hits}      Last pair: {lastShot}");
        Row(278,"DAMAGE      H  Send two contacts      Cooldown 1 s",true);
        Row(309,$"Lives {lives}      Notices {notices}      Dead {dead}      Last pair: {lastHit}");
        Row(340,$"Invincible: {System.Math.Max(0,until-Time.timeAsDouble):F2} s");
        Row(391,"InputObserver   /   " + (Keyboard.current == null ? "NO KEYBOARD" : source),true);
        Row(436,"Test values only. Ground is manual. Contacts are direct calls, not physics.");
        Row(468,"Expected after reset: G then W -> Souls 10, HP 93.  H -> Lives 1, True / False.");
        GUI.color = Color.white;
    }

    void OnDestroy() => move?.Dispose();
}
#endif
