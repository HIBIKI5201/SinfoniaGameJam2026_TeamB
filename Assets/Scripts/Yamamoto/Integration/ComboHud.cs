using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Yamamoto.AudioTools;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 連続撃破の表示。敵を倒した場所に「2Combo!」と一時的に出し、5の倍数では音も鳴らす。
    /// 撃破の通知を受け取って見せるだけで、コンボの判定と倍率の計算は ComboManager が行う。
    /// </summary>
    public sealed class ComboHud : MonoBehaviour
    {
        private const int MilestoneStep = 5; // この倍数で音を足す
        private const int RaiseSemitones = 2, MaxSemitones = 12; // 節目ごとに上げる半音の数と、その上限

        private readonly List<ComboPopup> _popups = new List<ComboPopup>();
        private ComboManager _combo;
        private TMP_FontAsset _font;
        private Material _outline, _glow;
        private AudioGroup _milestoneSe;
        private GroupAudioPlayer _audio;

        public void Bind(ComboManager source)
        {
            _combo = source;
            if (_font) return;

            // 書体は、HUDにもとからある「Soul Text」に合わせる。
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                var soul = root.name == "Canvas" ? root.transform.Find("HUD/Soul Text") : null;
                if (!soul || !soul.TryGetComponent(out TMP_Text text)) continue;
                _font = text.font;
                break;
            }
            if (!_font) return;
            _outline = ComboPopup.OutlineMaterial(_font);
            _glow = ComboPopup.GlowMaterial(_font);
            _milestoneSe = Resources.Load<AudioGroup>("ComboMilestone");
        }

        private void OnEnable() => EnemyData.Died += OnEnemyDied;

        private void OnDisable()
        {
            EnemyData.Died -= OnEnemyDied;
            foreach (var popup in _popups)
                if (popup) Destroy(popup.gameObject);
            _popups.Clear();
        }

        private void OnDestroy()
        {
            Destroy(_outline);
            Destroy(_glow);
        }

        // 回数を足した後に届くので、ComboCount はこの敵を含んでいる。
        private void OnEnemyDied(EnemyData enemy)
        {
            if (!_combo || enemy.Combo != _combo) return; // コンボを数えない練習の敵など
            int count = _combo.ComboCount;
            if (count < Mathf.Max(2, _combo.HudThreshold)) return;

            if (count % MilestoneStep == 0) PlayMilestone(count / MilestoneStep);
            if (_font && Camera.main) ShowPopup(enemy.transform.position, count);
        }

        // 5で元の高さ、10、15…と進むほど高くなる。回数から決めるので、コンボが切れれば次は元の高さに戻る。
        private void PlayMilestone(int number)
        {
            int semitones = Mathf.Min((number - 1) * RaiseSemitones, MaxSemitones);
            if (!_audio) _audio = FindFirstObjectByType<GroupAudioPlayer>();
            if (_audio) _audio.PlaySeWithPitch(_milestoneSe, Mathf.Pow(2f, semitones / 12f));
        }

        private void ShowPopup(Vector3 point, int count)
        {
            var latest = ComboPopup.Create(Camera.main, _font, _outline, _glow, point, count);
            // 文字が重なる古い表示は消し、最新の回数だけを残す。離れていれば両方見せる。
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var old = _popups[i];
                if (old && !old.Overlaps(latest)) continue;
                if (old) Destroy(old.gameObject);
                _popups.RemoveAt(i);
            }
            _popups.Add(latest);
        }
    }
}
