using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace Eldoria.UI.RoyalGold.V2
{
    public interface IValoriaPaintedPortrait
    {
        Bounds SourceRendererBounds();
        void AppendPreviewCorners(Vector3 offset, bool ignoreRootActive, List<Vector3> points);
    }

    public static class ValoriaPortraitSurface
    {
        public static Bounds BoundsOf(List<Vector3> points)
        {
            var bounds=new Bounds(points[0],Vector3.zero);
            foreach(var point in points)bounds.Encapsulate(point);
            return bounds;
        }

        // Only replace the disposable copy. Existing camera, lights, viewport, key
        // and control geometry stay authoritative. Use the live tier's same material.
        public static Mesh FaceCamera(MeshFilter copy, Camera camera)
        {
            var material=copy.GetComponent<MeshRenderer>().sharedMaterial;
            var texture=material.mainTexture;
            float ratio=(float)texture.width/texture.height;
            const float margin=.05f;
            float h=2f*camera.orthographicSize*(1f-2f*margin)*Mathf.Min(1f,camera.aspect/ratio);
            var cameraTransform=camera.transform;
            float distance=Vector3.Dot(copy.GetComponent<MeshRenderer>().bounds.center-cameraTransform.position,cameraTransform.forward);
            var center=cameraTransform.position+cameraTransform.forward*distance;
            var uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
            var vertices=new Vector3[uv.Length];
            for(int i=0;i<uv.Length;i++)
                vertices[i]=copy.transform.InverseTransformPoint(center+cameraTransform.right*((uv[i].x-.5f)*h*ratio)+cameraTransform.up*((uv[i].y-.5f)*h));
            var mesh=new Mesh {name="Selected building / isolated paint",vertices=vertices,uv=uv,triangles=new[]{0,2,1,1,2,3}};
            mesh.RecalculateBounds();mesh.RecalculateNormals();
            copy.sharedMesh=mesh;
            return mesh;
        }
    }

    /// <summary>One cached 256px view of the canonical selected building meshes.
    /// Copies render data only: no gameplay scripts, colliders, clocks or model imports.</summary>
    public sealed class RoyalGoldV3BuildingPreview : MonoBehaviour
    {
        public Func<string, GameObject> ModelFor;
        public Func<string, Texture> IllustrationFor;
        RawImage image;
        RenderTexture texture;
        GameObject lastModel;
        string lastKey;
        public bool HasModelPreview => image && image.enabled && texture && image.texture == texture;
        public bool HasIllustratedPreview => image && image.enabled && image.texture && image.texture != texture;
        public void Initialize(RawImage target) { image = target; image.raycastTarget = false; }
        public bool Show(string id, string level)
        {
            var illustration=IllustrationFor?.Invoke(id);
            if(illustration){
                image.texture=illustration;image.enabled=true;lastModel=null;lastKey=null;
                float r=illustration.width/(float)illustration.height;
                image.uvRect=r>=1?new Rect(0,(1-r)*.5f,1,r):new Rect((1-1/r)*.5f,0,1/r,1);
                return true;
            }
            image.uvRect=new Rect(0,0,1,1);
            var model = ModelFor != null ? ModelFor(id) : null;
            string key = id + ":" + level;
            if (model == lastModel && key == lastKey && HasModelPreview) return true;
            lastModel = model; lastKey = key;
            image.enabled = false;
            if (!model) return false;
            // The isolated snapshot never changes the real object's layers,
            // visibility, materials, transform, or the city/world cameras.
            var stage = new GameObject("Temporary canonical building preview");
            stage.hideFlags = HideFlags.HideAndDontSave;
            stage.transform.position = new Vector3(0, -10000, 0);
            Bounds bounds = default;
            bool any = false;
            var posedMeshes=new System.Collections.Generic.List<Mesh>();
            try
            {
                foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    var source = filter.GetComponent<MeshRenderer>();
                    if (!filter.sharedMesh || !source || !source.enabled || source.forceRenderingOff) continue;
                    bool visible = true;
                    for (var t = filter.transform; t && t != model.transform; t = t.parent)
                        if (!t.gameObject.activeSelf) { visible = false; break; }
                    if (!visible) continue;
                    var part = new GameObject("Preview mesh");
                    part.layer = 31;
                    part.transform.SetParent(stage.transform, false);
                    part.transform.localPosition = filter.transform.position - model.transform.position;
                    part.transform.rotation = filter.transform.rotation;
                    part.transform.localScale = filter.transform.lossyScale;
                    part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    var renderer = part.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = source.sharedMaterials;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    if (any) bounds.Encapsulate(renderer.bounds); else { bounds = renderer.bounds; any = true; }
                }
                foreach(var source in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if(!source.enabled||source.forceRenderingOff||!source.sharedMesh)continue;
                    var mesh=new Mesh();source.BakeMesh(mesh);posedMeshes.Add(mesh);
                    var part=new GameObject("Preview posed encounter");part.layer=31;
                    part.transform.SetParent(stage.transform,false);
                    part.transform.localPosition=source.transform.position-model.transform.position;
                    part.transform.rotation=source.transform.rotation;
                    part.transform.localScale=source.transform.lossyScale;
                    part.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=part.AddComponent<MeshRenderer>();renderer.sharedMaterials=source.sharedMaterials;
                    renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                    if(any)bounds.Encapsulate(renderer.bounds);else{bounds=renderer.bounds;any=true;}
                }
                if (!any) return false;
                var paint=model.GetComponent<IValoriaPaintedPortrait>();
                var paintCopy=paint!=null?stage.GetComponentInChildren<MeshFilter>():null;
                if(paintCopy) {
                    var points=new List<Vector3>();
                    paint.AppendPreviewCorners(stage.transform.position-model.transform.position,true,points);
                    if(points.Count>0)bounds=ValoriaPortraitSurface.BoundsOf(points);
                }
                if (!texture)
                {
                    texture = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32);
                    texture.name = "Canonical building thumbnail";
                    texture.Create();
                }
                var cameraObject = new GameObject("One-shot building camera");
                cameraObject.transform.SetParent(stage.transform, false);
                var camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.aspect = 1;
                camera.cullingMask = 1 << 31;
                camera.clearFlags = CameraClearFlags.SolidColor;
                // Warm architect's vellum, sampled behind the genuine model. No
                // composited photo or change to the canonical city mesh.
                camera.backgroundColor = new Color(.89f, .814f, .666f, 1);
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.nearClipPlane = .01f;
                float radius = Mathf.Max(.1f, bounds.extents.magnitude);
                camera.farClipPlane = radius * 8;
                camera.orthographicSize = radius * 1.08f;
                camera.transform.rotation = Quaternion.Euler(25, -25, 0);
                camera.transform.position = bounds.center - camera.transform.forward * radius * 3;
                camera.targetTexture = texture;
                var lightObject = new GameObject("Preview key light");
                lightObject.transform.SetParent(stage.transform, false);
                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.cullingMask = 1 << 31;
                light.intensity = 1.2f;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(45, -35, 0);
                if(paintCopy)posedMeshes.Add(ValoriaPortraitSurface.FaceCamera(paintCopy,camera));
                camera.Render();
                camera.targetTexture = null;
                image.texture = texture;
                image.enabled = true;
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("BUILDING_PREVIEW_UNAVAILABLE " + id + " " + error.GetType().Name);
                return false;
            }
            finally { stage.SetActive(false); Destroy(stage);foreach(var mesh in posedMeshes)Destroy(mesh); }
        }
        void OnDestroy()
        {
            if (texture) { texture.Release(); Destroy(texture); }
        }
    }
}

