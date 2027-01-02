using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 慟哭の台パンで叩く場所を選ぶ。画面の中の床・天井・左右の壁を調べて、その中からランダムに決める。
    /// 左腕は頭より左、右腕は頭より右だけを叩き、2つの拳は必ず別の面にする（高さの違う床どうしは同じ面）。
    /// シスターが逃げ込める面が1つも残らない組み合わせは使わない。
    /// </summary>
    public sealed class NakigaraFistSpots
    {
        /// <summary>叩ける場所1つ分。</summary>
        public sealed class Spot
        {
            public int Face;                 // Ups の番号。床・天井・左右の壁の区別
            public Vector2 Point, Up;        // 叩く点と、面から離れる向き
            public float Height;             // 拳を振り上げられる高さ
            public NakigaraWavePath[] Paths; // 衝撃波の道。調べるまではnull
            public bool[] Blocks;            // シスターが立てる面ごとに、ここを叩くと逃げ込めなくなるか。調べるまではnull
        }

        /// <summary>振り上げた拳から、さらに離して肩を置く距離。</summary>
        public const float ShoulderBack = 1.2f;

        private const float Across = 0.5f, Deep = 0.5f; // 画面を調べる間隔（ユニット）
        private const float LowestRaise = 2.5f;  // これより狭い所は、拳を振り上げられないので叩かない
        private const float FromAxis = 1f;       // 頭の縦軸から離す距離。腕の太さの分
        private const float BetweenFists = 3f;   // 2つの拳を離す距離
        private const float FromHead = 2.4f;     // 頭と拳が重ならないように離す距離
        private const float SisterSize = 0.6f;   // 拳をよけるのに要る、シスターの体の分
        private const float WaveReach = 1.2f;    // 立つ場所がこれより波の道に近ければ、波が届くとみなす
        private const float EscapeLength = 14f;  // 逃げ込める面を探す距離

        // 面が向いている向き。重力が下のとき、床・天井・右の壁・左の壁の順。
        private static readonly Vector2[] Ups = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

        /// <summary>片腕分の候補と、選んだ結果。</summary>
        private sealed class Arm
        {
            public float Side;     // 左腕は-1、右腕は1
            public bool Works;     // 壊れていないか
            public int Last = -1;  // 直前に叩いた面。まだなければ-1
            public readonly List<Spot>[] Faces = { new List<Spot>(), new List<Spot>(), new List<Spot>(), new List<Spot>() };
        }

        private readonly Arm _left = new Arm { Side = -1f }, _right = new Arm { Side = 1f };
        private readonly List<Vector2> _stands = new List<Vector2>(); // シスターが今から行ける、上下左右の面の点
        private readonly List<bool> _washed = new List<bool>();       // その点に、頭の叩きつけの波がこれから来るか
        private readonly List<(int left, int right)> _pairs = new List<(int, int)>();

        /// <summary>選んだ場所。叩かない腕はnull。</summary>
        public Spot Left { get; private set; }
        public Spot Right { get; private set; }

        /// <summary>その腕の、面ごとの候補。検証用。</summary>
        public IReadOnlyList<List<Spot>> FacesOf(NakigaraParts arm) => (arm == NakigaraParts.LeftArm ? _left : _right).Faces;

        /// <summary>拳が着弾した面を覚える。次は、なるべく別の面を選ぶ。</summary>
        public void Remember(NakigaraParts arm, Vector2 up) =>
            (arm == NakigaraParts.LeftArm ? _left : _right).Last = System.Array.FindIndex(Ups, one => Vector2.Dot(one, up) > 0.9f);

        /// <summary>戦いのやり直しで、直前に叩いた面を忘れる。</summary>
        public void Forget() => _left.Last = _right.Last = -1;

        /// <summary>残っている腕で叩く場所を選ぶ。両腕で叩ける組み合わせがなければ片腕だけ、それもなければどちらもnull。</summary>
        /// <param name="head">頭の中心。ここを通る縦軸で、泣骸から見た左右を分ける。</param>
        /// <param name="seconds">この秒数の後まで、画面に残る場所だけにする。</param>
        /// <param name="raise">拳を振り上げる高さ。天井などが近ければ、低くする。</param>
        /// <param name="radius">拳の判定の半径。</param>
        /// <param name="running">頭の叩きつけで、もう走っている波のうち、まだ通り過ぎていない所。</param>
        public void Pick(NakigaraBrain boss, Vector2 head, float seconds, float raise, float radius, List<Vector2> running)
        {
            Left = Right = null;
            _left.Works = boss.Working(NakigaraParts.LeftArm) != NakigaraParts.None;
            _right.Works = boss.Working(NakigaraParts.RightArm) != NakigaraParts.None;
            FindStands(boss, running);
            for (int face = 0; face < Ups.Length; face++)
            {
                _left.Faces[face].Clear();
                _right.Faces[face].Clear();
                Collect(boss, face, head, seconds, raise, radius);
                Shuffle(_left.Faces[face]);
                Shuffle(_right.Faces[face]);
            }
            if (_left.Works && _right.Works && PickPair(boss, radius)) return;
            // 片腕だけで叩く。両腕があれば、どちらを使うかもランダムにする。
            Arm first = Random.value < 0.5f ? _left : _right, second = first == _left ? _right : _left;
            Spot spot = PickOne(boss, first, second, radius, out Arm user);
            if (user == _left) Left = spot;
            else Right = spot;
        }

        // 左右の腕で別の面を叩く組み合わせを1つ選ぶ。直前と同じ面が少ない組み合わせから順に調べる。
        private bool PickPair(NakigaraBrain boss, float radius)
        {
            for (int repeats = 0; repeats <= 2; repeats++)
            {
                _pairs.Clear();
                for (int left = 0; left < Ups.Length; left++)
                    for (int right = 0; right < Ups.Length; right++)
                        if (left != right && Repeats(_left, left) + Repeats(_right, right) == repeats) _pairs.Add((left, right));
                Shuffle(_pairs);
                foreach (var (left, right) in _pairs)
                    if (PickSpots(boss, _left.Faces[left], _right.Faces[right], radius)) return true;
            }
            return false;
        }

        private static int Repeats(Arm arm, int face) => arm.Last == face ? 1 : 0;

        private bool PickSpots(NakigaraBrain boss, List<Spot> lefts, List<Spot> rights, float radius)
        {
            foreach (var left in lefts)
                foreach (var right in rights)
                {
                    if (Vector2.Distance(left.Point, right.Point) < BetweenFists || !LeavesEscape(boss, left, right, radius)) continue;
                    Left = left;
                    Right = right;
                    return true;
                }
            return false;
        }

        private Spot PickOne(NakigaraBrain boss, Arm first, Arm second, float radius, out Arm user)
        {
            for (int repeats = 0; repeats <= 1; repeats++)
                foreach (var arm in new[] { first, second })
                {
                    user = arm;
                    if (!arm.Works) continue;
                    int start = Random.Range(0, Ups.Length);
                    for (int i = 0; i < Ups.Length; i++)
                    {
                        int face = (start + i) % Ups.Length;
                        if (Repeats(arm, face) != repeats) continue;
                        foreach (var spot in arm.Faces[face])
                            if (LeavesEscape(boss, spot, null, radius)) return spot;
                    }
                }
            user = first;
            return null;
        }

        // 画面の中で、face の向きの面を全部調べて、頭より左なら左腕、右なら右腕の候補に入れる。
        private void Collect(NakigaraBrain boss, int face, Vector2 head, float seconds, float raise, float radius)
        {
            Vector2 up = Ups[face];
            var right = new Vector2(up.y, -up.x);
            // どの向きでも画面の端まで届くように、画面の対角線の長さで調べる。
            float size = new Vector2(boss.View.Width, boss.View.Height).magnitude;
            for (float x = -size * 0.5f; x <= size * 0.5f; x += Across)
            {
                Vector2 top = boss.View.CenterPosition + right * x + up * (size * 0.5f);
                for (float moved = 0f; moved < size; moved += Deep)
                {
                    Vector2 from = top - up * moved;
                    if (!boss.View.ContainsPoint(from) || boss.IsWall(from)) continue;
                    if (!boss.FindWall(from, -up, size - moved, out Vector2 point, out Vector2 normal, true)) break;
                    moved += Vector2.Distance(from, point);
                    // 拳の幅が全部、画面に入っている所だけを叩く。
                    Vector2 above = point + up * 0.1f;
                    if (Vector2.Dot(normal, up) < 0.9f || !boss.StaysInView(above + right * radius, seconds)
                        || !boss.StaysInView(above - right * radius, seconds)) continue;
                    // 角の先など、拳の幅だけ平らな石がない所は叩かない。
                    if (!boss.IsWall(point + right * 0.3f - up * 0.1f) || !boss.IsWall(point - right * 0.3f - up * 0.1f)) continue;

                    Arm arm = Vector2.Dot(point - head, boss.Motion.FaceRight) < 0f ? _left : _right;
                    float height = Mathf.Min(raise, RoomOnSide(boss, arm, point, up, head));
                    if (!arm.Works || height < LowestRaise) continue;
                    float lift = radius + 0.05f;
                    height = Mathf.Min(height, lift + boss.ClearLength(point + up * lift, up, radius * 0.9f, raise, true));
                    if (height < LowestRaise || NakigaraAttack.DistanceTo(head, point, point + up * height) < FromHead) continue;
                    arm.Faces[face].Add(new Spot { Face = face, Point = point, Up = up, Height = height });
                }
            }
        }

        // 振り上げた拳と肩が、頭の縦軸を越えて反対側へ出ない高さ。叩く点がもう軸に近すぎれば0。
        private static float RoomOnSide(NakigaraBrain boss, Arm arm, Vector2 point, Vector2 up, Vector2 head)
        {
            Vector2 outside = boss.Motion.FaceRight * arm.Side;
            float room = Vector2.Dot(point - head, outside) - FromAxis, toAxis = -Vector2.Dot(up, outside);
            if (room < 0f) return 0f;
            return toAxis > 0.1f ? room / toAxis - ShoulderBack : float.PositiveInfinity;
        }

        // ---- 逃げ道 ----

        // 今のシスターから行ける、上下左右の面を調べる。今いる面も数える。
        private void FindStands(NakigaraBrain boss, List<Vector2> running)
        {
            _stands.Clear();
            _washed.Clear();
            foreach (var up in Ups)
            {
                if (!boss.FindWall(boss.Sister, -up, EscapeLength, out Vector2 stand, out _, true)) continue;
                if (!boss.IsInNormalView(stand + up * 0.1f)) continue;
                _stands.Add(stand);
                _washed.Add(running.Exists(point => Vector2.Distance(point, stand) < WaveReach));
            }
        }

        // 拳をよけて行けて、波も来ない面が、1つでも残るか。other は片腕だけならnull。
        private bool LeavesEscape(NakigaraBrain boss, Spot one, Spot other, float radius)
        {
            FindBlocks(boss, one, radius);
            if (other != null) FindBlocks(boss, other, radius);
            for (int i = 0; i < _stands.Count; i++)
                if (!_washed[i] && !one.Blocks[i] && (other == null || !other.Blocks[i])) return true;
            return false;
        }

        private void FindBlocks(NakigaraBrain boss, Spot spot, float radius)
        {
            if (spot.Blocks != null) return;
            spot.Paths = boss.Waves.FindPaths(spot.Point, spot.Up);
            spot.Blocks = new bool[_stands.Count];
            for (int i = 0; i < _stands.Count; i++)
                spot.Blocks[i] = IsHitOnWay(spot, boss.Sister, _stands[i], radius) || IsOnWave(spot, _stands[i]);
        }

        private static bool IsHitOnWay(Spot spot, Vector2 from, Vector2 to, float radius)
        {
            for (float height = 0f; height <= spot.Height; height += 0.3f)
                if (NakigaraAttack.DistanceTo(spot.Point + spot.Up * height, from, to) < radius + SisterSize) return true;
            return false;
        }

        private static bool IsOnWave(Spot spot, Vector2 stand)
        {
            foreach (var path in spot.Paths)
                for (float moved = 0f; moved <= path.Length; moved += 0.4f)
                    if (Vector2.Distance(path.At(moved), stand) < WaveReach) return true;
            return false;
        }

        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int other = Random.Range(0, i + 1);
                (list[i], list[other]) = (list[other], list[i]);
            }
        }
    }
}
