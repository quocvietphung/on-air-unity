using System.Linq;
using UnityEditor;

namespace StarkeStimmen.EditorTools
{
    /// <summary>
    /// Import settings for the MPFB2 characters and the CC0 animation file (taken over from Arcane Courtyard, same author):
    /// every file is Humanoid with mixamorig bone names, so Unity maps them and the clips play on every character.
    /// </summary>
    public sealed class CharacterImport : AssetPostprocessor
    {
        public const string Dir = "Assets/Art/Characters/MPFB/";
        public const string AnimFile = Dir + "CC0_Anims.fbx";

        static readonly string[] Looping = { "Idle", "Idle_Neutral", "Walk", "Run" };

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Dir)) return;
            var importer = (ModelImporter)assetImporter;
            bool anims = assetPath == AnimFile;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = anims;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = anims ? ModelImporterMaterialImportMode.None : ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }

        /// <summary>Names the CC0 clips by their take and sets looping; only needed if the clips come in unnamed.</summary>
        public static void ConfigureClips()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(AnimFile);
            if (importer == null) return;
            ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation c in clips)
            {
                string name = c.takeName.Contains("|") ? c.takeName.Substring(c.takeName.LastIndexOf('|') + 1) : c.takeName;
                c.name = name;
                c.loopTime = Looping.Contains(name);
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }
}
