using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Wordbound
{
    public sealed class MedievalLaneSketchFeature : FullScreenPassRendererFeature
    {
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Camera camera = renderingData.cameraData.camera;
            if (camera.cameraType == CameraType.Game && camera.gameObject.scene.name == "MedievalLane")
                base.AddRenderPasses(renderer, ref renderingData);
        }
    }
}
