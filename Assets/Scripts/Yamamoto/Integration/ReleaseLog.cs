using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 公開版では、命中や契約などの記録（Debug.Log）を出さない。
    /// 警告、エラー、例外は今までどおり残す。エディターと Development Build では何も変えない。
    /// </summary>
    internal static class ReleaseLog
    {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void HideNormalLogs() => Debug.unityLogger.filterLogType = LogType.Warning;
#endif
    }
}
