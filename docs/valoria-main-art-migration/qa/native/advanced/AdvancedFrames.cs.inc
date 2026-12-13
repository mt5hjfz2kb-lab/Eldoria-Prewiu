        // Runs inside the canonical editor fixture in a disposable source checkout only.
        static System.Collections.IEnumerator AdvancedGuard()
        {
            string save = null;
            byte[] before = null;
            Exception failure = null;
            try
            {
                Need(host.City.Probe && host.City.Clock is ValoriaReferenceCleanGameplay.TestClock,
                    "Advanced inventory requires a disposable probe and test clock.");
                save = host.City.SaveFile;
                before = File.Exists(save) ? File.ReadAllBytes(save) : null;
            }
            catch (Exception error) { failure = error; }
            if (failure != null)
            {
                Debug.LogException(failure);
                EditorApplication.Exit(1);
                yield break;
            }
            var sequence = AdvancedFrames();
            for (;;)
            {
                bool more = false;
                try { more = sequence.MoveNext(); }
                catch (Exception error) { failure = error; }
                if (!more || failure != null) break;
                yield return sequence.Current;
            }
            try
            {
                if (before == null) File.Delete(save);
                else File.WriteAllBytes(save,before);
                Need(before == null ? !File.Exists(save) : before.SequenceEqual(File.ReadAllBytes(save)),
                    "Disposable probe save restoration failed.");
            }
            catch (Exception error) { Debug.LogException(error); failure = error; }
            if (failure != null) Debug.LogException(failure);
            EditorApplication.Exit(failure == null ? 0 : 1);
        }

        static System.Collections.IEnumerator AdvancedFrames()
        {
            var ui = BreachWatchHud.Install(host);
            Need(ui && ui.ProductionPresentation && ui.IndependentCanvas && ui.LegacyPresentationHidden,
                "Main production presentation is required.");
            var folder = Path.Combine(Environment.GetEnvironmentVariable("VALORIA_MIGRATION_OUTPUT"),"advanced-fixture");
            Directory.CreateDirectory(folder);
            var failedCaptures=new System.Collections.Generic.List<Exception>();
            void CaptureViewport(string label,int width,int height,Func<bool> verify)
            {
                try { Capture(ui,folder,label,width,height,verify); }
                catch(InvalidOperationException error)
                {
                    // Capture restores the camera and render target in finally. Record
                    // each unmet visual assertion without suppressing independent states.
                    var failure=new InvalidOperationException(label+" "+width+"x"+height+": "+error.Message,error);
                    failedCaptures.Add(failure);
                    Debug.LogException(failure);
                }
            }
            void Frame(string label, Func<bool> verify)
            {
                CaptureViewport(label,390,844,verify);
                CaptureViewport(label,844,390,verify);
            }
            // A reload can legitimately queue a new canonical chapter page.
            // Advance only its real foreground control, never close the modal
            // by hiding it, mutating the narrative state or firing a command.
            System.Collections.IEnumerator DrainAdvancedNarrative()
            {
                for(int page=0;page<40 && host.Hud.NarrativeOpen;page++)
                {
                    var narrativeControl=host.Hud.Modal.Extra;
                    Debug.Log("VALORIA_NARRATIVE_DRAIN step="+page+
                        " button="+(narrativeControl?narrativeControl.name:"<none>")+
                        " label="+(narrativeControl?narrativeControl.GetComponentInChildren<Text>()?.text:"")+
                        " revision="+host.City.Gateway.Snapshot().Revision);
                    ClickActualMailControl(ui,narrativeControl,false);
                    yield return null;
                }
                Need(!host.Hud.NarrativeOpen,"Narrative still blocks the advanced capture");
                Need(!host.Hud.Modal.gameObject.activeSelf,
                    "An unrelated canonical modal blocks advanced input");
            }
            var seed = host.City.Gateway.Snapshot();
            var marchSeed = JsonUtility.FromJson<PlayerState>(JsonUtility.ToJson(seed));
            seed.EngendroDefeated = seed.ScoutDefeated = seed.JourneyComplete = true;
            seed.ChapterThree.FissureClosed = seed.ChapterThree.LyraRecruited = true;
            seed.ChapterProgress.MarchConfirmed = true;
            seed.Available = new ArmyRoster { ArcherT1 = 195 };
            seed.PreparedTroops = new ArmyRoster();
            seed.MarchConfigured = false;
            seed.March = new MarchState();
            seed.ExtraMarches = new List<MarchState>();
            seed.ChapterThree.InvestigationEndsUtcTicks = 0;
            seed.Retention.Orders = new List<ScoutOrder>();
            foreach (var beat in new[]{"start","world","mark","barracks","secured","frontier-open","fissure-closed",
                     "march-preparation","vigilants-introduction","scouts-introduction"})
                if (!seed.ChapterProgress.SeenNarrative.Contains(beat)) seed.ChapterProgress.SeenNarrative.Add(beat);
            foreach (int level in new[]{4,5})
            {
                seed.BastionLevel = level;
                seed.SawmillLevel = seed.BarracksLevel = seed.ChapterThree.GranaryLevel = level;
                seed.ChapterThree.StoneworksLevel = level == 5 ? 5 : 0;
                seed.ChapterThree.DevelopmentPriority = level == 4 ? "" : "civil";
                new Eldoria.Infrastructure.FileStateStore(host.City.SaveFile).Save(seed);
                host.City.ReloadForProbe();
                yield return new WaitForSecondsRealtime(.5f);
                var cityNarrative=DrainAdvancedNarrative();
                while(cityNarrative.MoveNext())yield return cityNarrative.Current;
                ui.SelectBuilding("");
                yield return null;
                Frame("city-level-"+level,()=>!host.InWorld && host.City.Gateway.Snapshot().BastionLevel == level);
                if (level == 4)
                {
                    ui.SelectBuilding("bastion");
                    yield return null;
                    Frame("bastion-before-priority",()=>ui.SelectedBuildingId=="bastion" &&
                          string.IsNullOrEmpty(host.City.Gateway.Snapshot().ChapterThree.DevelopmentPriority));
                    ui.SelectBuilding("");
                    ui.Reflow(390,844);
                    var objective = ui.NativeCanvas.GetComponentsInChildren<Button>()
                        .Single(x=>x.name=="Chapter side tablet");
                    var expanded=typeof(BreachWatchHud).GetField("fullObjective",BindingFlags.Instance|BindingFlags.NonPublic);
                    Need(expanded!=null && !(bool)expanded.GetValue(ui),"Expected collapsed objective.");
                    ClickActualMailControl(ui,objective,false);
                    yield return null;
                    Need(!(bool)expanded.GetValue(ui),"Council must open independently before priority selection.");
                    {
                        var choices = ui.NativeCanvas.GetComponentsInChildren<Button>()
                            .Where(x=>x.name=="Choose production" || x.name=="Choose defense" || x.name=="Choose civil").ToArray();
                        Need(choices.Length==3 && choices.All(x=>x.interactable),"Corrected Council choices unavailable.");
                        if (RequiresExperimentalAdvancedArt())
                        {
                            const string councilArt="ValoriaModular25D/UI/CoronaBrecha/";
                            var donorOrder=Resources.Load<Sprite>(councilArt+"world_rune");
                            var donorSheet=Resources.Load<Sprite>(councilArt+"activity_panel_wide");
                            var councilRoot=host.Hud.GetComponent<RoyalGoldV3BuildingScreens>().VisibleRoot;
                            Need(donorSheet && councilRoot && councilRoot.GetComponent<Image>().sprite==donorSheet,
                                "Bastion IV council lost the Experimental painted sheet.");
                            Need(donorOrder && choices.All(x=>x.targetGraphic is Image face && face.enabled &&
                                face.sprite==donorOrder && face.type==Image.Type.Simple),
                                "Bastion IV decisions must use the Experimental order button.");
                        }
                        Frame("council-before-priority",()=>string.IsNullOrEmpty(host.City.Gateway.Snapshot().ChapterThree.DevelopmentPriority));
                        ui.Reflow(390,844);
                        yield return null;
                        var councilScreen=host.Hud.GetComponent<RoyalGoldV3BuildingScreens>();
                        Need(councilScreen,"Actual canonical council component missing.");
                        var councilGateway=typeof(RoyalGoldV3BuildingScreens).GetField("gateway",BindingFlags.Instance|BindingFlags.NonPublic);
                        var councilMessage=typeof(RoyalGoldV3BuildingScreens).GetField("message",BindingFlags.Instance|BindingFlags.NonPublic);
                        Need(councilGateway!=null && councilMessage!=null,"Canonical council diagnostic fields missing.");
                        Need(object.ReferenceEquals(councilGateway.GetValue(councilScreen),host.City.Gateway),"Council still bound to a prior probe gateway.");
                        var beforeChoice=host.City.Gateway.Snapshot();
                        Debug.Log("VALORIA_COUNCIL_BEFORE revision="+beforeChoice.Revision+" tier="+beforeChoice.BastionLevel+" priority="+beforeChoice.ChapterThree.DevelopmentPriority+" open="+councilScreen.IsOpen+" selected="+councilScreen.BuildingId);
                        ClickActualMailControl(ui,choices.Single(x=>x.name=="Choose civil"),false);
                        var afterChoice=host.City.Gateway.Snapshot();
                        Debug.Log("VALORIA_COUNCIL_AFTER revision="+afterChoice.Revision+" priority="+afterChoice.ChapterThree.DevelopmentPriority+" message="+councilMessage.GetValue(councilScreen)+" open="+councilScreen.IsOpen+" selected="+councilScreen.BuildingId);
                        for (int i=0;i<120 && host.City.Gateway.Snapshot().ChapterThree.DevelopmentPriority!="civil";i++) yield return null;
                        var committed=host.City.Gateway.Snapshot();
                        Need(committed.ChapterThree.DevelopmentPriority=="civil" && committed.Revision>beforeChoice.Revision,
                             "Actual Council control did not commit civil priority and advance the gateway revision.");
                        yield return null;
                        ClickActualMailControl(ui,objective,false);
                        yield return null;
                    }
                    Frame("objective-expanded",()=>(bool)expanded.GetValue(ui));
                    ClickActualMailControl(ui,objective,false);
                }
            }
            host.TrySetWorld(true);
            for (int i=0; i<600 && !host.InWorld; i++) yield return null;
            Need(host.InWorld,"Canonical world entry unavailable.");
            foreach (int preset in new[]{2,1,0})
            {
                host.WorldNavigation.SetZoomLevel(preset,true);
                yield return new WaitForSecondsRealtime(.25f);
                // The exact Main hotspot must keep its physical pick layer
                // even when a visual-only replacement is installed.
                var meat = host.WorldRoot.GetComponentsInChildren<Eldoria.Presentation.WorldHotspot>(true)
                    .Single(x=>x.Id=="meat-valoria");
                Need(meat.gameObject.layer==8 && meat.GetComponent<BoxCollider>() &&
                     meat.GetComponent<BoxCollider>().gameObject==meat.gameObject,
                     "Meat reserve lost the canonical layer-8 pick surface.");
                Frame("world-preset-"+preset,()=>{
                    if(preset==1)VerifyWorldNameplates(ui);
                    return host.InWorld && host.WorldCamera.enabled;
                });
            }
            // Reuse the canonical three-march fixture's Barracks I troop capacity.
            marchSeed.SawmillLevel=1;
            marchSeed.BastionLevel=3;
            marchSeed.ChapterThree.LyraRecruited=true;
            marchSeed.BarracksLevel=1;
            marchSeed.Available=new ArmyRoster { ArcherT1=195 };
            marchSeed.MarchConfigured=false;
            marchSeed.PreparedTroops=new ArmyRoster();
            marchSeed.March=new MarchState();
            marchSeed.ExtraMarches=new List<MarchState>();
            marchSeed.ChapterThree.InvestigationEndsUtcTicks=0;
            marchSeed.Retention.Orders=new List<ScoutOrder>();
            new Eldoria.Infrastructure.FileStateStore(host.City.SaveFile).Save(marchSeed);
            host.City.ReloadForProbe();
            yield return new WaitForSecondsRealtime(.3f);
            if (!host.InWorld) host.TrySetWorld(true);
            for (int i=0; i<600 && !host.InWorld; i++) yield return null;
            Need(host.InWorld,"World view was not restored after installing the marches fixture.");
            var gateway = host.City.Gateway;
            void Command(string id,string kind,string target)
            {
                var live=gateway.Snapshot();
                Need(gateway.Execute(new GameCommand(id,live.PlayerId,kind,target,live.Revision)).Ok,
                    "Main gateway rejected advanced fixture command "+id);
            }
            Command("inventory-gather","Gather","forest-valoria");
            Command("inventory-prepare-lyra","ConfigureMarch","march-main:60:lyra");
            Command("inventory-quarry","Gather","quarry-valoria");
            Command("inventory-prepare-aldric","ConfigureMarch","march-main:60:aldric");
            Command("inventory-fight","Fight","corrupt-scout");
            ((ValoriaReferenceCleanGameplay.TestClock)host.City.Clock).Step(1);
            yield return new WaitForSecondsRealtime(.4f);
            // The original save can legitimately open Sir Aldric's frontier dialogue.
            // Advance the actual foreground control before examining the moving armies.
            var marchesNarrative=DrainAdvancedNarrative();
            while(marchesNarrative.MoveNext())yield return marchesNarrative.Current;
            Frame("three-active-marches",()=>host.InWorld && !host.Hud.NarrativeOpen &&
                MarchCapacityRules.ActiveCount(gateway.Snapshot(),host.City.Clock.UtcTicks)==3);
            // The input and selected panels get a fresh independent copy of the
            // populated Bastion V probe, after all preceding evidence is saved.
            new Eldoria.Infrastructure.FileStateStore(host.City.SaveFile).Save(seed);
            host.City.ReloadForProbe();
            yield return new WaitForSecondsRealtime(.5f);
            if(!host.InWorld)host.TrySetWorld(true);
            for(int i=0;i<600;i++){
                var current=host.City.Gateway.Snapshot().WorldCreatureLocations;
                if(host.InWorld && current.Any(x=>x.Alive && x.CreatureKind=="boar") &&
                    current.Any(x=>x.Alive && x.CreatureKind=="spawnling"))break;
                yield return null;
            }
            Need(host.InWorld,"World entry unavailable for selected creature evidence.");
            host.WorldNavigation.SetZoomLevel(1,true);
            yield return new WaitForSecondsRealtime(.3f);
            var encounterNarrative=DrainAdvancedNarrative();
            while(encounterNarrative.MoveNext())yield return encounterNarrative.Current;
            Need(host.InWorld,"Narrative completion did not preserve the world");
            foreach(var kind in new[]{"boar","spawnling"})
            {
                var creature=host.City.Gateway.Snapshot().WorldCreatureLocations
                    .First(x=>x.Alive && x.CreatureKind==kind);
                Need(host.Select(creature.TargetId),"Canonical selection rejected "+creature.TargetId);
                yield return null;
                var selectionNarrative=DrainAdvancedNarrative();
                while(selectionNarrative.MoveNext())yield return selectionNarrative.Current;
                Need(host.InWorld && ui.SelectedBuildingId==creature.TargetId,
                    "Narrative completion changed the selected regional encounter");
                string title=kind=="boar"?(host.English?"Boar":"Jabalí"):(host.English?"Spawn":"Engendro");
                var stats=WorldCreatureCatalog.For(kind,creature.Level);
                string reward=host.Reward(stats.RewardWood,stats.RewardStone);
                Frame("regional-"+kind,()=>{
                    var texts=ui.NativeCanvas.GetComponentsInChildren<Text>(false);
                    return !host.Hud.NarrativeOpen && !host.Hud.Modal.gameObject.activeSelf &&
                        ui.SelectedBuildingId==creature.TargetId &&
                        texts.Any(x=>x.name=="Real building name" && x.isActiveAndEnabled && x.text==title) &&
                        texts.Any(x=>x.name=="Real building level" && x.isActiveAndEnabled &&
                            x.text==(host.English?"LEVEL ":"NIVEL ")+creature.Level) &&
                        texts.Any(x=>x.name=="Real effects" && x.isActiveAndEnabled &&
                            x.text.EndsWith(reward,StringComparison.Ordinal));
                });
                var beforeCloseNarrative=DrainAdvancedNarrative();
                while(beforeCloseNarrative.MoveNext())yield return beforeCloseNarrative.Current;
                Need(ui.SelectedBuildingId==creature.TargetId,"Selected encounter changed before its real close");
                ClickActualMailControl(ui,ui.BuildingClose,false);
                yield return null;
                Need(string.IsNullOrEmpty(ui.SelectedBuildingId),"Encounter sheet did not close.");
            }
            if(failedCaptures.Count>0)throw new AggregateException("Advanced native capture failures",failedCaptures);
        }

        static bool RequiresExperimentalAdvancedArt()
        {
            var target = Environment.GetEnvironmentVariable("TARGET");
            Need(target == "main" || target == "integration",
                "Advanced capture requires an explicit TARGET of main or integration");
            return target == "integration";
        }

        static void VerifyWorldNameplates(BreachWatchHud ui)
        {
            Need(!ui.NativeCanvas.GetComponentsInChildren<RectTransform>(false).Any(x=>
                x.name=="Clarity / engendro-valoria" || x.name.StartsWith("Clarity / region1:spawnling:",StringComparison.Ordinal)),
                "Regional spawnling art is covered by the fixed close-up tier marker.");
            bool requiresExperimentalArt = RequiresExperimentalAdvancedArt();
            var rune=requiresExperimentalArt ? Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/world_rune") : null;
            if(requiresExperimentalArt) Need(rune,"Regional capture lacks the Experimental rune.");
            var titles=ui.NativeCanvas.GetComponentsInChildren<BuildingLabel>(false)
                .Where(x=>x.isActiveAndEnabled && x.name.StartsWith("Guidance ",StringComparison.Ordinal)
                    && x.Select && x.Select.isActiveAndEnabled && x.Select.IsInteractable()).ToArray();
            Need(titles.Any(x=>x.name=="Guidance valoria-map-city"),
                "Regional capture lacks the original clickable city nameplate.");
            if(requiresExperimentalArt)
            {
                var obstacles=titles.Select(label=>(RectTransform)label.Select.transform).ToList();
                var layer=ui.NativeCanvas.GetComponentsInChildren<RectTransform>(false)
                    .FirstOrDefault(t=>t.name=="Player clarity / non-interactive projected labels");
                if(layer)foreach(RectTransform tier in layer)
                {
                    if(!tier.gameObject.activeInHierarchy)continue;
                    var rect=RectTransformUtility.CalculateRelativeRectTransformBounds(layer,tier);
                    foreach(var block in obstacles)
                    {
                        var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(layer,block);
                        Need(!rect.Intersects(bounds),"Projected tier overlaps "+block.name+" / "+tier.name);
                    }
                    obstacles.Add(tier);
                }
            }
            foreach(var label in titles)
            {
                var face=label.Select.targetGraphic as Image;
                Need(face && face.isActiveAndEnabled && face.canvas==ui.NativeCanvas && (!requiresExperimentalArt || face.sprite==rune) &&
                    face.raycastTarget && label.Label && label.Label.isActiveAndEnabled &&
                    ExecuteEvents.GetEventHandler<IPointerClickHandler>(face.gameObject)==label.Select.gameObject,
                    "Regional label must use the existing clickable control and the expected visual treatment: "+label.name);
                var actual=new Vector3[4];var expected=new Vector3[4];
                face.rectTransform.GetWorldCorners(actual);
                ((RectTransform)label.Select.transform).GetWorldCorners(expected);
                for(int i=0;i<4;i++)Need((actual[i]-expected[i]).sqrMagnitude<.0001f,
                    "Regional rune changed Main's selectable rectangle: "+label.name);
            }
        }

        // Reconstruct each route from the saved terrain waypoints. The dormant
        // dotted-line painter retains the samples; the standard and its direction
        // arrow are the parts that the approved map actually shows.
        static void VerifyMarchOrder(Text label,MarchState march,int slot,Camera camera)
        {
            var root=label.transform.parent.parent as RectTransform;
            var layer=root.parent as RectTransform;
            var route=layer.GetComponentsInChildren<ValoriaMarchRouteGraphic>(true)
                .Single(x=>x.name=="Authoritative expedition route "+(slot+1));
            var field=typeof(ValoriaMarchRouteGraphic).GetField("points",BindingFlags.Instance|BindingFlags.NonPublic);
            var samples=field?.GetValue(route) as Vector2[];
            Need(samples!=null && samples.Length==25 && march.Route!=null && march.Route.Count>=2,
                 "Missing saved path or projected samples for "+march.TargetId);
            var waypoints=march.Route.Select(p=>new Vector3(p.X,p.Y,p.Z)).ToArray();
            var distance=new float[waypoints.Length];
            for(int i=1;i<waypoints.Length;i++)distance[i]=distance[i-1]+Vector3.Distance(waypoints[i-1],waypoints[i]);
            Need(distance[distance.Length-1]>0f,"Saved expedition has zero-length path");
            Vector2 ProjectSaved(float fraction,float rise)
            {
                float along=Mathf.Clamp01(fraction)*distance[distance.Length-1];
                int end=1;
                while(end+1<distance.Length && distance[end]<along)end++;
                float between=Mathf.InverseLerp(distance[end-1],distance[end],along);
                var world=Vector3.Lerp(waypoints[end-1],waypoints[end],between)+Vector3.up*rise;
                var point=camera.WorldToViewportPoint(world);
                return layer.rect.min+Vector2.Scale(layer.rect.size,new Vector2(point.x,point.y));
            }
            for(int j=0;j<samples.Length;j++)
                Need(Vector2.Distance(samples[j],ProjectSaved(j/(float)(samples.Length-1),1.5f))<.25f,
                     "Projected route differs from saved waypoint path: "+march.TargetId+" sample "+j);
            Need(march.Phase=="outbound","Expected a travelling order in this three-army fixture.");
            long ticks=host.City.Clock.UtcTicks;
            float fraction=1f-(float)((march.PhaseEndsUtcTicks-ticks)/(double)TimeSpan.TicksPerSecond/SliceRules.TravelSeconds);
            var direction=ProjectSaved(fraction,3f)-root.anchoredPosition;
            var arrow=root.Find("Offscreen expedition direction "+(slot+1)) as RectTransform;
            if(direction.magnitude>4f*root.localScale.x+.25f)
                Need(arrow && arrow.gameObject.activeInHierarchy &&
                    Vector2.Angle((Vector2)(arrow.localRotation*Vector3.right),direction)<1f,
                    "Visible standard no longer points to its actual travelling army: "+march.TargetId);
            string hero=slot==0?(host.English?"No hero":"Sin héroe"):slot==1?"Lyra":"Aldric";
            long seconds=Math.Max(0,(march.PhaseEndsUtcTicks-ticks)/TimeSpan.TicksPerSecond);
            string caption=hero+"\n"+march.Troops.Total+(host.English?" troops":" tropas")+" · "+
                (seconds/60)+":"+(seconds%60).ToString("00");
            Need(label.text==caption,"Visible party, troops or deadline differs from actual order: "+march.TargetId);
        }

        static void VerifyExpeditionInk(BreachWatchHud ui,Camera camera,RenderTexture rt,
            Texture2D original,int width,int height)
        {
            var labels=ui.NativeCanvas.GetComponentsInChildren<Text>(false)
                .Where(x=>x.isActiveAndEnabled && x.name.StartsWith(
                    "Expedition hero troops and real deadline ",StringComparison.Ordinal)).ToArray();
            Need(labels.Length==3,"The active Canvas must own all three live expedition captions.");
            var orders=MarchCapacityRules.WorldMarches(host.City.Gateway.Snapshot()).ToArray();
            Need(orders.Select(m=>m.TargetId).SequenceEqual(new[]{"forest-valoria","quarry-valoria","corrupt-scout"}),
                "The three original saved march targets are required.");
            var before=original.GetPixels32();
            var hidden=new Texture2D(width,height,TextureFormat.RGB24,false);
            var prior=RenderTexture.active;
            try
            {
                for(int slot=0;slot<orders.Length;slot++)
                {
                    var label=labels.Single(x=>x.name=="Expedition hero troops and real deadline "+(slot+1));
                    VerifyMarchOrder(label,orders[slot],slot,camera);
                    Need(label.canvas==ui.NativeCanvas && !label.raycastTarget &&
                         !string.IsNullOrEmpty(label.text) && label.text.Contains(":"),
                         "The march deadline must be rendered on the actual non-interactive marker.");
                    var corners=new Vector3[4];
                    label.rectTransform.GetWorldCorners(corners);
                    var pts=corners.Select(c=>RectTransformUtility.WorldToScreenPoint(camera,c)).ToArray();
                    float left=pts.Min(p=>p.x),right=pts.Max(p=>p.x);
                    float bottom=pts.Min(p=>p.y),top=pts.Max(p=>p.y);
                    Need(left>=-1f && right<=width+1f && bottom>=-1f && top<=height+1f,
                         "March caption is outside the visible viewport: "+label.name);
                    MeasureCaptionInk(label,camera,rt,hidden,before,
                        Rect.MinMaxRect(left,bottom,right,top),out var changed,out _,out _);
                    Need(changed>8,"No visible march caption ink: "+label.name);
                    Debug.Log("VALORIA_EXPEDITION_GLYPHS "+width+"x"+height+" "+label.name+" pixels="+changed);
                }
            }
            finally{RenderTexture.active=prior;Object.DestroyImmediate(hidden);}
        }

        static void MeasureCaptionInk(Text label,Camera camera,RenderTexture rt,Texture2D hidden,
            Color32[] before,Rect region,out int changed,out int lowest,out int highest)
        {
            changed=0;lowest=rt.height;highest=-1;
            try
            {
                label.enabled=false;
                Canvas.ForceUpdateCanvases();camera.Render();
                RenderTexture.active=rt;
                hidden.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);hidden.Apply();
                var after=hidden.GetPixels32();
                int x0=Mathf.Max(0,Mathf.FloorToInt(region.xMin));
                int x1=Mathf.Min(rt.width,Mathf.CeilToInt(region.xMax));
                int y0=Mathf.Max(0,Mathf.FloorToInt(region.yMin));
                int y1=Mathf.Min(rt.height,Mathf.CeilToInt(region.yMax));
                for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++)
                {
                    int i=y*rt.width+x;
                    int delta=Mathf.Abs(before[i].r-after[i].r)+Mathf.Abs(before[i].g-after[i].g)+
                        Mathf.Abs(before[i].b-after[i].b);
                    if(delta<=45)continue;
                    changed++;lowest=Mathf.Min(lowest,y);highest=Mathf.Max(highest,y);
                }
            }
            finally{label.enabled=true;Canvas.ForceUpdateCanvases();camera.Render();}
        }

        static void VerifyObjectiveInk(BreachWatchHud ui,Camera camera,RenderTexture rt,Texture2D original)
        {
            var labels=ui.NativeCanvas.GetComponentsInChildren<Text>(false);
            var body=labels.Single(x=>x.name=="Actual objective" && x.isActiveAndEnabled);
            var progress=labels.Single(x=>x.name=="Objective progress" && x.isActiveAndEnabled);
            Need(body.text==ui.CurrentSnapshot.Objective && progress.text==ui.CurrentSnapshot.ObjectiveProgress,
                 "The tablet must display the actual objective and progress.");
            var corners=new Vector3[4];
            ((RectTransform)body.transform.parent).GetWorldCorners(corners);
            var pts=corners.Select(c=>RectTransformUtility.WorldToScreenPoint(camera,c)).ToArray();
            var tablet=Rect.MinMaxRect(pts.Min(p=>p.x),pts.Min(p=>p.y),pts.Max(p=>p.x),pts.Max(p=>p.y));
            var before=original.GetPixels32();
            var hidden=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            var prior=RenderTexture.active;
            try
            {
                MeasureCaptionInk(body,camera,rt,hidden,before,tablet,out var bodyCount,out var bodyBottom,out _);
                MeasureCaptionInk(progress,camera,rt,hidden,before,tablet,out var count,out var bottom,out var top);
                Need(bodyCount>8 && count>4 && bodyBottom>top+1 && bottom>=tablet.yMin+3,
                     "Objective and progress ink overlap or touch the lower rim: "+body.text+
                     " "+rt.width+"x"+rt.height+" gap="+(bodyBottom-top));
                Debug.Log("VALORIA_LATE_OBJECTIVE_INK "+rt.width+"x"+rt.height+" gap="+(bodyBottom-top));
            }
            finally{RenderTexture.active=prior;Object.DestroyImmediate(hidden);}
        }
