using UnityEngine;
using UnityEngine.InputSystem;
using Yamamoto.Player;

namespace Yamamoto.Tests
{
    /// <summary>場外復帰の試遊シーン専用。ライフ・被弾・場外をキーで用意し、状態を表示する。本編には置かない。</summary>
    public sealed class YamamotoRecoveryTest : MonoBehaviour
    {
        [SerializeField] private GameManager _game;
        [SerializeField] private LifeManager _life;
        [SerializeField] private CanteraController _lamp;

        private PlayerRecovery _recovery;
        private PlayerDamageController _damage;
        private MiasmaDetector _area;
        private GUIStyle _style;
        private int _count;
        private bool _lostLife;

        private void Update()
        {
            if (_recovery == null) Find();
            var keys = Keyboard.current;
            if (keys == null || _recovery == null || _game.CurrentState != GameState.Playing || Time.timeScale <= 0f) return;
            if (keys.digit1Key.wasPressedThisFrame) _life.Configure(1, 3);
            if (keys.digit2Key.wasPressedThisFrame) _life.Configure(2, 3);
            if (keys.digit3Key.wasPressedThisFrame) _life.Configure(3, 3);
            if (keys.pKey.wasPressedThisFrame) _damage.TryProjectile(_recovery.transform.position, Vector2.right);
            if (keys.oKey.wasPressedThisFrame) MoveOutside();
        }

        // 進行方向の後ろ側へ、体が完全に出る位置まで動かす。
        private void MoveOutside()
        {
            Vector2 behind = -_lamp.MoveDirection;
            SafeArea view = _area.Frame.Current;
            Vector2 viewRight = Quaternion.Euler(0f, 0f, view.RotationAngle) * Vector2.right;
            bool sideways = Mathf.Abs(Vector2.Dot(viewRight, behind)) > 0.5f;
            float half = (sideways ? view.Width : view.Height) * 0.5f;
            _recovery.GetComponent<Rigidbody2D>().position = view.CenterPosition + behind * (half + 1f);
        }

        private void Find()
        {
            _recovery = FindFirstObjectByType<PlayerRecovery>();
            if (_recovery == null) return;
            _damage = _recovery.GetComponent<PlayerDamageController>();
            _area = FindFirstObjectByType<MiasmaDetector>();
            _recovery.Started += Count;
        }

        private void Count(bool lostLife)
        {
            _count++;
            _lostLife = lostLife;
        }

        private void OnDestroy()
        {
            if (_recovery != null) _recovery.Started -= Count;
        }

        private void OnGUI()
        {
            if (_recovery == null) return;
            _style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 12 };
            string last = _count == 0 ? "まだなし" : _lostLife ? "ライフ1消費" : "消費なし";
            string state = _recovery.Active ? "転移中" : _recovery.Waiting ? "空き待ち" : _area.IsInside ? "画面内" : "画面外";
            GUI.Box(new Rect(8, Screen.height - 98, 262, 90),
                "場外復帰の試遊\n" +
                "1/2/3：ライフを1/2/3にする\n" +
                "O：画面の外へ出す　P：弾の被弾を起こす\n" +
                $"ライフ {_life.Life}　無敵 残り{_damage.Receiver.Remaining:F2}秒\n" +
                $"状態 {state}　復帰 {_count}回（直前：{last}）", _style);
        }
    }
}
