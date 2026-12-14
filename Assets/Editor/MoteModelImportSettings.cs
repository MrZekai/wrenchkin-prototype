using System;
using UnityEditor;

namespace Wrenchkin.Editor
{
    /// <summary>Stable Unity import settings for the MOTE-01 runtime FBX.</summary>
    public sealed class MoteModelImportSettings : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.EndsWith(
                "Assets/Resources/MOTE-01/MOTE-01_v1.2_Modular.fbx",
                StringComparison.OrdinalIgnoreCase))
                return;

            var model = (ModelImporter)assetImporter;
            model.globalScale = 1f;
            model.useFileScale = true;
            model.meshCompression = ModelImporterMeshCompression.Off;
            model.isReadable = false;
            model.optimizeMeshPolygons = true;
            model.optimizeMeshVertices = true;
            model.preserveHierarchy = true;
            model.optimizeGameObjects = false;
            model.addCollider = false;
            model.importAnimation = false;
            model.importCameras = false;
            model.importLights = false;
            // Runtime explicitly selects variants; do not bake FBX visibility.
            model.importVisibility = false;
            model.importNormals = ModelImporterNormals.Import;
            model.importTangents = ModelImporterTangents.CalculateMikk;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            model.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }
    }
}
