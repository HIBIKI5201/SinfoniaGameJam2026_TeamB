using System.Collections;
using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// クリアの後、シスターが灯と一緒に歩いて、画面の外の出口へ出ていく。第4〜7で使う。
    /// 出口は1か所。床に立っていれば右へ、逆さの天井に立っていれば（画面が回っているので）左へ歩いて見える。
    /// カメラはその場に残し、二人だけが画面から出る。暗転は TrialStageFlow が行う。
    /// </summary>
    [DefaultExecutionOrder(205)] // CameraControllerが灯を追った後、霧や背景を描く前
    public sealed class TrialExitWalk : MonoBehaviour
    {
        [SerializeField] private PlayerMovement _player;
        [SerializeField] private CanteraController _lamp;
        [SerializeField] private CameraController _camera;
        [SerializeField, Tooltip("出口。クリアしたときの画面の外で、歩いて行ける通路の中に置く")] private Transform _exit;
        [Header("歩いて出口へ行けない場所でクリアしたとき（壁に立っている、間に壁がある、空中など）")]
        [SerializeField, Tooltip("暗転の間に移す足元の場所。回転は重力の向き。空なら移さない")] private Transform _walkStart;
        [SerializeField, Tooltip("移すときの暗転。_walkStartを使うなら必ず入れる")] private StageCurtain _curtain;
        [SerializeField, Min(0.01f), Tooltip("移すときに、暗くする時間と明ける時間（秒）")] private float _fadeSeconds = 0.25f;
        [Header("歩き方")]
        [SerializeField, Range(0.1f, 1f), Tooltip("歩く速さ。1で走る速さ")] private float _walkSpeed = 0.75f;
        [SerializeField, Tooltip("歩く間の灯の場所。シスターの体から、進む方へx、頭の方へy")] private Vector2 _lampOffset = new Vector2(1.5f, 1f);
        [SerializeField, Min(0.1f), Tooltip("灯がその場所へ寄る速さ（ユニット/秒）")] private float _lampSpeed = 7f;
        [SerializeField, Min(0f), Tooltip("灯が動き始めてから、シスターが歩き出すまで（秒）")] private float _noticeSeconds = 0.5f;
        [SerializeField, Min(0.1f), Tooltip("壁などにつかえて、出口へ近づけないまま待つ時間。過ぎたら歩くのをやめて終える")] private float _stuckSeconds = 0.4f;
        [SerializeField, Min(0.1f), Tooltip("進めていても、この秒数で終える")] private float _limitSeconds = 6f;

        private bool _holding;
        private Vector3 _cameraPoint;

        /// <summary>
        /// 出口に着くまで待つ。Endingの中で yield return して使う。
        /// 歩いて行けない場所にいれば、_walkStartへ移してから歩く。_walkStartが空なら、つかえた所ですぐに終える。
        /// </summary>
        public IEnumerator Play()
        {
            _cameraPoint = _camera.transform.position;
            _holding = true;
            // 画面の外へ出ても、場外の警告を出さない。次の開始でTrialSessionがもう一度動かす。
            _camera.GetComponent<MiasmaDetector>().EndPlay();
            // 入力ではなく、演出がシスターを動かす。
            _player.GetComponent<PlayerMovementInput>().enabled = false;
            if (_walkStart != null && !CanWalkOut()) yield return MoveToWalkStart();
            _player.SetMovementLocked(false);

            Vector2 right = _player.Axes.RightDirection;
            float direction = Mathf.Sign(Distance(right));
            float nearest = float.PositiveInfinity, stuck = 0f;
            for (float time = 0f; time < _limitSeconds && Distance(right) * direction > 0.05f; time += Time.deltaTime)
            {
                LeadLamp(right * direction);
                if (time >= _noticeSeconds)
                {
                    _player.SetHorizontalInput(direction * _walkSpeed);
                    float left = Vector2.Distance(_exit.position, _player.transform.position);
                    if (left < nearest - 0.05f)
                    {
                        nearest = left;
                        stuck = 0f;
                    }
                    else stuck += Time.deltaTime;
                    if (stuck > _stuckSeconds) break;
                }
                yield return null;
            }
            _player.SetMovementLocked(true);
        }

        /// <summary>カメラを灯に戻す。各試練のResetStageで呼ぶ。</summary>
        public void Stop() => _holding = false;

        // 出口の通路の床か天井に立っていて、出口までの間に壁がないか。足場の切れ目までは見ない。
        private bool CanWalkOut()
        {
            Vector2 body = _player.transform.position, right = _player.Axes.RightDirection;
            Vector2 way = (Vector2)_exit.position - body;
            float along = Vector2.Dot(way, right);
            if (!_player.IsGrounded || Mathf.Abs(along) < Mathf.Abs(Vector2.Dot(way, _player.Axes.UpDirection))) return false;
            var hits = Physics2D.RaycastAll(body, right * Mathf.Sign(along), Mathf.Abs(along));
            return !System.Array.Exists(hits, hit => PlayerMovement.IsTerrain(hit.collider));
        }

        // 灯とカメラの場所は変えない。
        private IEnumerator MoveToWalkStart()
        {
            _player.SetMovementLocked(true);
            yield return _curtain.FadeBlack(1f, _fadeSeconds);
            _player.GetComponent<GravityController>().SetGravity(Mathf.RoundToInt(_walkStart.eulerAngles.z / 90f));
            // 重力を置き直すと場外の判定も始まり直すので、もう一度止める。
            _camera.GetComponent<MiasmaDetector>().EndPlay();
            var box = _player.GetComponent<BoxCollider2D>();
            float half = Mathf.Abs(box.transform.lossyScale.y) * box.size.y * 0.5f + box.edgeRadius;
            _player.PlaceAt(_walkStart.position + _walkStart.up * (half + 0.03f));
            yield return _curtain.FadeBlack(0f, _fadeSeconds);
        }

        // 今の足場に沿って測った、出口までの距離。シスターから見て右が正。
        private float Distance(Vector2 right) => Vector2.Dot(_exit.position - _player.transform.position, right);

        private void LeadLamp(Vector2 forward)
        {
            Vector2 target = (Vector2)_player.transform.position + forward * _lampOffset.x + _player.Axes.UpDirection * _lampOffset.y;
            Vector2 now = Vector2.MoveTowards(_lamp.transform.position, target, _lampSpeed * Time.deltaTime);
            _lamp.transform.position = new Vector3(now.x, now.y, _lamp.transform.position.z);
        }

        private void LateUpdate()
        {
            if (_holding) _camera.transform.position = _cameraPoint;
        }
    }
}
