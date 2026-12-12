using System.Collections.Generic;
using Eldoria.UI.RoyalGold.V2;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.BreachWatch
{
    // The canonical board owns its landscape, earned markers and contract paint.
    [DefaultExecutionOrder(31000)]
    public sealed class BreachWatchRecoveredRetentionArt : MonoBehaviour
    {
        const string PaperName="Reference parchment / visual only";
        readonly HashSet<Graphic> owned=new HashSet<Graphic>();
        readonly Dictionary<Graphic,bool> hidden=new Dictionary<Graphic,bool>();
        readonly Dictionary<Image,Color> paperColors=new Dictionary<Image,Color>();
        readonly Dictionary<Image,(Sprite sprite,Image.Type type,Color color,bool outline)> plaques=
            new Dictionary<Image,(Sprite,Image.Type,Color,bool)>();
        readonly List<Text> contractInk=new List<Text>();
        RoyalGoldV3VigilantsLivingLandscape backdrop;
        RoyalGoldV3VigilantsParallax depth;
        RoyalGoldV3ScoutDiscoverySeals discoveries;
        RoyalGoldV3StageTrailGraphic stageTrail;
        bool oldTrailEnabled;
        Vector2 oldDepthMin,oldDepthMax;
        bool scouts,installed;
        public bool Installed=>installed && backdrop && backdrop.isActiveAndEnabled;
        public int VisibleDiscoveryMask=>Installed && scouts && discoveries &&
            discoveries.isActiveAndEnabled ? discoveries.PaintedMask : 0;
        public int RestoredPlaneCount=>Installed ? 1+(scouts || !depth ? 0 : depth.VisibleStructuralPlanes) : 0;
        public bool RestoredScoutPainting=>Installed && scouts && backdrop.texture &&
            backdrop.texture.name=="scouts-painterly-v2";
        public bool Owns(Graphic graphic)=>graphic && owned.Contains(graphic);

        public bool Initialize(RectTransform screen,bool isScouts)
        {
            if(installed)return true;
            scouts=isScouts;
            backdrop=screen.GetComponentInChildren<RoyalGoldV3VigilantsLivingLandscape>(true);
            if(!backdrop || !backdrop.texture || backdrop.texture.name!=
                (scouts?"scouts-painterly-v2":"clean_backdrop"))return false;
            var stone=Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/activity_panel_wide");
            if(!stone)return false;
            owned.Add(backdrop);
            backdrop.SetUnshadedPainting(true);
            if(scouts)
            {
                discoveries=screen.GetComponentInChildren<RoyalGoldV3ScoutDiscoverySeals>(true);
                var atlas=Resources.Load<Texture2D>("EldoriaRetention/scout-medallions-v5");
                if(!discoveries || !atlas){Restore();return false;}
                discoveries.SetPaintedAtlas(atlas);
                owned.Add(discoveries);
                foreach(var contract in screen.GetComponentsInChildren<RoyalGoldV3ScoutContractGraphic>(true))
                {
                    if(!contract.EmblemOnly || contract.mainTexture!=atlas){Restore();return false;}
                    owned.Add(contract);
                }
                foreach(var shadow in screen.GetComponentsInChildren<RoyalGoldV3ScoutPaperDepth>(true))
                    if(shadow.Role==RoyalGoldV3ScoutPaperDepth.MaterialLayer.DeskContact)owned.Add(shadow);
            }
            else
            {
                var planes=screen.GetComponentInChildren<RoyalGoldV3VigilantsParallax>(true);
                if(!planes || !planes.HasStructuralB11 || planes.MaterializedPlaneCount!=6){Restore();return false;}
                stageTrail=screen.GetComponentInChildren<RoyalGoldV3StageTrailGraphic>(true);
                if(!stageTrail){Restore();return false;}
                oldTrailEnabled=stageTrail.enabled;
                owned.Add(stageTrail);
                depth=planes;
                oldDepthMin=depth.rectTransform.offsetMin;oldDepthMax=depth.rectTransform.offsetMax;
                depth.rectTransform.offsetMin=backdrop.rectTransform.offsetMin;
                depth.rectTransform.offsetMax=backdrop.rectTransform.offsetMax;
                for(int i=0;i<depth.MaterializedPlaneCount;i++)owned.Add(depth.StructuralPlane(i));
            }

            foreach(var graphic in screen.GetComponentsInChildren<Graphic>(true))
            {
                if(graphic is Text label)
                {
                    if(scouts && (label.name=="Readable contract heading" ||
                        label.name=="Real scout order reward and status"))contractInk.Add(label);
                    continue;
                }
                if(graphic is RawImage raw && !scouts && raw.name=="Current guardian / reference skull banner")
                {
                    if(!raw.texture || raw.texture.name!="guardian-banner-v4"){Restore();return false;}
                    owned.Add(raw);
                }
                else if(graphic is Image image && scouts && image.name==PaperName)
                {
                    if(!image.sprite || image.sprite.texture.name!="scout-parchment-v3"){Restore();return false;}
                    paperColors.Add(image,image.color);
                    image.color=new Color(.96f,.91f,.81f,1f);
                    owned.Add(image);
                }
                else if(graphic is Image plaque && (plaque.name=="Gilded map progress / real stages and discoveries" ||
                    plaque.name=="Cartographer / last discovered report"))
                {
                    var outline=plaque.GetComponent<Outline>();
                    plaques.Add(plaque,(plaque.sprite,plaque.type,plaque.color,outline && outline.enabled));
                    if(outline)outline.enabled=false;
                    plaque.sprite=stone;plaque.type=Image.Type.Sliced;plaque.color=Color.white;
                    owned.Add(plaque);
                }
                if(!owned.Contains(graphic) && !(graphic is RawImage) &&
                    graphic.GetType().Name.StartsWith("RoyalGold") && !(graphic is RoyalGoldV3StageTrailGraphic))
                {
                    hidden.Add(graphic,graphic.enabled);
                    graphic.enabled=false;
                }
            }
            if(stageTrail)
            {
                // The production presenter can run before this destination is adopted.
                // Only retire its decorative child bound to this very same live route.
                foreach(var route in stageTrail.GetComponentsInChildren<BreachWatchRetentionRoute>(true))
                {
                    if(route.Source!=stageTrail || route.transform.parent!=stageTrail.transform)continue;
                    route.gameObject.SetActive(false);Destroy(route.gameObject);
                }
                stageTrail.enabled=true;
                stageTrail.SetVerticesDirty();
            }
            installed=true;Synchronize();return true;
        }

        public bool TryStyleText(Text text)
        {
            if(!installed || !scouts || !text)return false;
            if(text.name=="Readable contract heading")text.color=new Color(.25f,.15f,.075f,1f);
            else if(text.name=="Real scout order reward and status")text.color=new Color(.23f,.20f,.15f,1f);
            else return false;
            return true;
        }
        public void Synchronize()
        {
            if(!installed)return;
            foreach(var pair in hidden)if(pair.Key)pair.Key.enabled=false;
            foreach(var label in contractInk)TryStyleText(label);
        }
        void LateUpdate()=>Synchronize();
        void OnEnable(){Canvas.willRenderCanvases+=Synchronize;}
        void OnDisable(){Canvas.willRenderCanvases-=Synchronize;}
        public void Restore()
        {
            installed=false;
            if(backdrop)backdrop.SetUnshadedPainting(false);
            if(discoveries)discoveries.SetPaintedAtlas(null);
            if(stageTrail)stageTrail.enabled=oldTrailEnabled;
            if(depth)
            {
                depth.rectTransform.offsetMin=oldDepthMin;
                depth.rectTransform.offsetMax=oldDepthMax;
            }
            foreach(var pair in plaques)
            {
                if(!pair.Key)continue;
                pair.Key.sprite=pair.Value.sprite;pair.Key.type=pair.Value.type;pair.Key.color=pair.Value.color;
                var outline=pair.Key.GetComponent<Outline>();
                if(outline)outline.enabled=pair.Value.outline;
            }
            foreach(var pair in paperColors)if(pair.Key)pair.Key.color=pair.Value;
            foreach(var pair in hidden)if(pair.Key)pair.Key.enabled=pair.Value;
            hidden.Clear();owned.Clear();plaques.Clear();paperColors.Clear();contractInk.Clear();
            backdrop=null;depth=null;discoveries=null;stageTrail=null;
        }
        void OnDestroy()=>Restore();
    }
}
