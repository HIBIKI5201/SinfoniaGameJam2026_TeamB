using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 難易度選択の画面。3枚のカードと、数値をまとめて開閉する「詳細を見る」を持つ。
    /// 画面は Resources/DifficultyView.prefab。開始と戻る先はTitleManagerが決める。
    /// </summary>
    public sealed class DifficultyView : MonoBehaviour
    {
        [Serializable]
        private sealed class Card
        {
            public Button button;
            public RectTransform board;
            public Image paper;
            [Tooltip("選択中だけ見せる光")] public GameObject glow;
            [Tooltip("詳細を開いたときだけ見せる数値")] public GameObject details;
            public TMP_Text startSouls, quota, speed, scoreRate;
        }

        [SerializeField, Tooltip("EASY・NORMAL・HARDの順")] private Card[] _cards;
        [SerializeField] private Button _detail, _back;
        [SerializeField] private TMP_Text _detailLabel;
        [SerializeField, Tooltip("詳細を閉じたときのカードの高さ")] private float _closedHeight = 390;
        [SerializeField, Tooltip("詳細を開いたときのカードの高さ")] private float _openHeight = 590;
        [SerializeField, Tooltip("選択していないカードの紙の色")] private Color _dimmed = new Color(0.85f, 0.83f, 0.81f);

        public Button Back => _back;
        public bool DetailsOpen { get; private set; }

        /// <summary>難易度のカードを押した。</summary>
        public event Action<Difficulty> Chosen;

        private void Awake()
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                var difficulty = (Difficulty)i;
                _cards[i].button.onClick.AddListener(() => Chosen?.Invoke(difficulty));
            }
            _detail.onClick.AddListener(() => ShowDetails(!DetailsOpen));
        }

        /// <summary>詳細を閉じ、NORMALを選んだ状態で開く。</summary>
        public void Open(GameBalanceSettings settings, MenuNavigation menu)
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                var value = settings.For((Difficulty)i);
                float speed = settings.overrideSpeed ? settings.comparisonSpeed : value.speed;
                _cards[i].startSouls.text = value.startSouls.ToString("#,0");
                _cards[i].quota.text = value.quota.ToString("#,0");
                _cards[i].speed.text = speed.ToString("0.00");
                _cards[i].scoreRate.text = "×" + value.scoreRate.ToString("0.0");
            }
            gameObject.SetActive(true);
            ShowDetails(false);
            menu.Show((int)Difficulty.Normal, _cards[0].button, _cards[1].button, _cards[2].button, _detail, _back);
        }

        // 「詳細を見る」は動かさず、カードだけを伸び縮みさせる。続けて押してもカードには当たらない。
        private void ShowDetails(bool open)
        {
            DetailsOpen = open;
            _detailLabel.text = open ? "▲ 詳細を閉じる" : "▼ 詳細を見る";
            foreach (var card in _cards)
            {
                card.details.SetActive(open);
                card.board.sizeDelta = new Vector2(card.board.sizeDelta.x, open ? _openHeight : _closedHeight);
            }
        }

        // 選択はMenuNavigationが決めるので、ここでは見た目だけを合わせる。
        private void LateUpdate()
        {
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            foreach (var card in _cards)
            {
                bool isSelected = selected == card.button.gameObject;
                card.glow.SetActive(isSelected);
                card.paper.color = isSelected ? Color.white : _dimmed;
            }
        }
    }
}
