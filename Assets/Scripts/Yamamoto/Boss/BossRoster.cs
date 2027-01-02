using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 出現するボスの候補。最後の契約が成功した後に Pick を呼び、返ったPrefabを1体だけ生成する。
    /// 本編の契約の処理にはまだつないでいない。今は検証シーンだけが使う。
    /// </summary>
    [CreateAssetMenu(menuName = "Sinfonia/Boss Roster")]
    public sealed class BossRoster : ScriptableObject
    {
        [SerializeField] private BossBattle[] _candidates;

        /// <summary>候補から同じ確率で1体を選ぶ。候補がなければnull。</summary>
        public BossBattle Pick() =>
            _candidates.Length == 0 ? null : _candidates[Random.Range(0, _candidates.Length)];
    }
}
