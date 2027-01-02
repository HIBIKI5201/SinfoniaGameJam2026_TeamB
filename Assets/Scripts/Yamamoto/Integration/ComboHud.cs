using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Yamamoto.AudioTools;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 連続撃破の表示と音。敵を倒した場所に「2Combo!」と一時的に出し、2連続からは撃破のたびに音も鳴らす。
    /// 撃破の通知を受け取って見せるだけで、コンボの判定と倍率の計算は ComboManager が行う。
    /// </summary>
    public sealed class ComboHud : MonoBehaviour
    {
        private const int FirstSoundCount = 2; // この連続数から音を鳴らす
        // 2連続、3連続…10連続で、元の高さから上げる半音の数。11連続からは最後の高さのまま鳴らす。
        private static readonly int[] Semitones = { 0, 2, 4, 6, 7, 8, 9, 10, 12 };

        private readonly List<ComboPopup> _popups = new List<ComboPopup>();
        private ComboManager _combo;
        private TMP_FontAsset _font;
        private Material _outline, _glow;
        private AudioGroup _comboSe;
        private GroupAudioPlayer _audio;

        public void Bind(ComboManager source)
        {
            _combo = source;
            // 音は書体と関係なく用意する。書体が見つからなくても音は鳴る。
            if (!_comboSe) _comboSe = Resources.Load<AudioGroup>("ComboMilestone");
            if (!_font) FindFont();
        }

        private void FindFont()
        {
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
            if (count >= FirstSoundCount) PlayComboSe(count);
            if (count >= Mathf.Max(2, _combo.HudThreshold) && _font && Camera.main)
                ShowPopup(enemy.transform.position, count);
        }

        // 高さは連続数だけで決めるので、コンボが切れれば次は元の高さに戻る。
        private void PlayComboSe(int count)
        {
            // ポーズ中と、本編のプレイ中でないときは鳴らさない。敵の音（EnemyAudio）と同じ条件。
            if (Time.timeScale <= 0f || !GameAudioController.AllowsEnemySe) return;
            int step = Mathf.Min(count - FirstSoundCount, Semitones.Length - 1);
            if (!_audio) _audio = FindFirstObjectByType<GroupAudioPlayer>();
            if (_audio) _audio.PlaySeWithPitch(_comboSe, Mathf.Pow(2f, Semitones[step] / 12f));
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
