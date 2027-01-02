using UnityEditor;
using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>
    /// Web向けに取り込むときだけ、音源の読み込み方を変える。
    /// 音源と.metaには手を入れずに済み、Gitに入れていない音源にも同じ設定が必ず掛かる。
    /// 曲かどうかは、Windows向けの設定が「Streaming」かで見分ける。
    /// </summary>
    internal sealed class WebAudioImport : AssetPostprocessor
    {
        // 設定の内容を変えたら番号を上げる。取り込み済みの音源にも反映される。
        public override uint GetVersion() => 3;

        private AudioImporterSampleSettings _original;

        private void OnPreprocessAudio()
        {
            if (context.selectedBuildTarget != BuildTarget.WebGL) return;
            var importer = (AudioImporter)assetImporter;
            _original = importer.defaultSampleSettings;

            var settings = _original;
            bool isMusic = settings.loadType == AudioClipLoadType.Streaming;
            settings.loadType = isMusic ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            // 効果音は先に読んでおく。鳴らすときに読み始めると、最初の1回が遅れる。
            if (!isMusic) settings.preloadAudioData = true;
            // Unity 6000.3ではWebだけの上書き設定を登録できないので、取り込む間だけ標準の設定を差し替える。
            importer.defaultSampleSettings = settings;
        }

        // 元に戻さないと、差し替えた設定が.metaへ書き込まれる。
        private void OnPostprocessAudio(AudioClip clip)
        {
            if (context.selectedBuildTarget != BuildTarget.WebGL) return;
            ((AudioImporter)assetImporter).defaultSampleSettings = _original;
        }
    }
}
