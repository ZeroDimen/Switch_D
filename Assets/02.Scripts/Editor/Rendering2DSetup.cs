using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using URP = UnityEngine.Rendering.Universal;

namespace SwitchD.EditorTools
{
    /// <summary>
    /// 2D 카메라 전용 URP 렌더러 (TechDesign 7.1).
    /// 기본 렌더러(PC_Renderer)를 복사해 SSAO 같은 "그림자처럼 어두워지는" 효과를 끄고,
    /// 현재 파이프라인 에셋의 렌더러 목록에 추가한다. 3D 카메라는 기존 렌더러를 그대로 쓴다.
    /// </summary>
    internal static class Rendering2DSetup
    {
        const string SourceRendererPath = "Assets/Settings/PC_Renderer.asset";
        const string Renderer2DPath = "Assets/Settings/PC_Renderer_2D.asset";

        /// <returns>파이프라인 렌더러 목록에서 2D 렌더러의 번호. 실패하면 -1 (그림자만 끈 상태로 진행).</returns>
        internal static int EnsureRenderer2D()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as URP.UniversalRenderPipelineAsset;
            if (pipeline == null)
            {
                Debug.LogWarning("[Switch_D] URP 파이프라인 에셋을 찾지 못해 2D 전용 렌더러를 만들지 않았습니다.");
                return -1;
            }

            var data2D = AssetDatabase.LoadAssetAtPath<URP.UniversalRendererData>(Renderer2DPath);
            if (data2D == null)
            {
                if (!AssetDatabase.CopyAsset(SourceRendererPath, Renderer2DPath))
                {
                    Debug.LogWarning($"[Switch_D] {SourceRendererPath}를 복사하지 못했습니다.");
                    return -1;
                }
                AssetDatabase.ImportAsset(Renderer2DPath);
                data2D = AssetDatabase.LoadAssetAtPath<URP.UniversalRendererData>(Renderer2DPath);
                if (data2D == null) return -1;
            }

            // 그림자처럼 보이는 효과 끄기 (SSAO 등)
            foreach (var feature in data2D.rendererFeatures)
            {
                if (feature == null) continue;
                if (feature.GetType().Name.Contains("AmbientOcclusion") && feature.isActive)
                {
                    feature.SetActive(false);
                    EditorUtility.SetDirty(feature);
                }
            }
            EditorUtility.SetDirty(data2D);

            // 파이프라인 렌더러 목록에 추가
            var so = new SerializedObject(pipeline);
            var list = so.FindProperty("m_RendererDataList");
            if (list == null || !list.isArray) return -1;

            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == data2D) return i;

            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = data2D;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Switch_D] 2D 전용 렌더러 추가: {Renderer2DPath} (그림자·SSAO 없음), 렌더러 번호 {list.arraySize - 1}");
            return list.arraySize - 1;
        }
    }
}
