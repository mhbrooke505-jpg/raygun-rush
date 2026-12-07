#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Import settings for the recorded sounds in Resources/Sfx: kept uncompressed (PCM, about 5.6 MB for all
/// of them), because lossy compression smears a gunshot's crack and pushes the limited blasts into clipping;
/// loaded up front so a shot plays without delay. The files are already mono, 44.1 kHz and levelled against
/// each other, so nothing here changes their sound (no force-to-mono, which would also normalize them and
/// undo the levelling).
/// </summary>
public class SfxImport : AssetPostprocessor
{
    // Raise this when the settings below change, so Unity reimports the clips with them
    public override uint GetVersion() { return 2; }

    void OnPreprocessAudio()
    {
        if (!assetPath.Replace('\\', '/').StartsWith("Assets/Resources/" + SoundBank.RecordedFolder + "/")) return;
        AudioImporter imp = (AudioImporter)assetImporter;
        imp.forceToMono = false;
        imp.loadInBackground = false;
        AudioImporterSampleSettings s = imp.defaultSampleSettings;
        s.loadType = AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.PCM;
        s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        imp.defaultSampleSettings = s;
    }
}
#endif
