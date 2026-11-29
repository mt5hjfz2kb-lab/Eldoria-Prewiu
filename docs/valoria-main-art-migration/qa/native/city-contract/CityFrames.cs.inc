        static System.Collections.IEnumerator CityContractFrames() {
            var ui=BreachWatchHud.Install(host);
            Need(ui && ui.ProductionPresentation && ui.IndependentCanvas && ui.LegacyPresentationHidden,
                "Cannot observe city without its actual production HUD");
            var root=Path.Combine(Environment.GetEnvironmentVariable("VALORIA_MIGRATION_OUTPUT"),"city-contract");
            var frames=Path.Combine(root,"fixture");Directory.CreateDirectory(frames);
            var original=JsonUtility.ToJson(host.City.Gateway.Snapshot());
            foreach(var size in new[]{new Vector2Int(390,844),new Vector2Int(844,390)}) {
                var camera=host.PlayerCamera;
                var prior=camera.targetTexture;float aspect=camera.aspect;
                var orientation=new RenderTexture(size.x,size.y,24);
                try {
                    orientation.Create();camera.targetTexture=orientation;camera.aspect=(float)size.x/size.y;
                    ui.Reflow(size.x,size.y);
                    for(int level=1;level<=5;level++) {
                        // Isolated progress fixtures used identically for Main and the integration.
                        // Gateway, player HUD, camera, physics and focus all remain production components.
                        var state=JsonUtility.FromJson<PlayerState>(original);
                        state.BastionLevel=level;
                        state.SawmillLevel=state.BarracksLevel=level==1?0:level;
                        state.ChapterThree.GranaryLevel=level>=3?level:0;
                        state.ChapterThree.StoneworksLevel=level>=5?level:0;
                        state.ScoutDefeated=state.EngendroDefeated=state.JourneyComplete=level>=3;
                        state.ChapterThree.LyraRecruited=state.ChapterThree.FissureClosed=level>=4;
                        state.ChapterThree.DevelopmentPriority=level==5?"civil":"";
                        foreach(var beat in new[]{"start","world","mark","barracks","secured","frontier-open","fissure-closed"})
                            if(!state.ChapterProgress.SeenNarrative.Contains(beat))state.ChapterProgress.SeenNarrative.Add(beat);
                        new Eldoria.Infrastructure.FileStateStore(host.City.SaveFile).Save(state);
                        host.City.ReloadForProbe();yield return new WaitForSecondsRealtime(.5f);
                        for(int page=0;page<40&&host.Hud.NarrativeOpen;page++){host.Hud.Modal.Extra.onClick.Invoke();yield return null;}
                        Need(!host.InWorld && !host.Hud.NarrativeOpen && host.PlayerCamera==camera,"City fixture could not settle");
                        foreach(var id in new[]{"overview","bastion","sawmill","barracks","granary","stoneworks"}) {
                            ui.SelectBuilding("");yield return null;
                            var spot=id=="overview"?null:host.FindTarget(id);
                            var colliders=spot?spot.GetComponents<Collider>():Array.Empty<Collider>();
                            bool available=spot && spot.isActiveAndEnabled && colliders.Any(c=>c.enabled);
                            if(available)Need(host.Select(spot.Id),"Canonical selection refused a city target "+id);
                            yield return null;yield return null;
                            var expected=available?(id=="barracks" && state.BarracksLevel>0?"upgrade-barracks":id):"";
                            Need((host.Selected??"")==expected && (ui.SelectedBuildingId??"")==expected,
                                "City selection disagrees with production dispatch");
                            Capture(ui,frames,"contract-"+level+"-"+id,size.x,size.y,
                                ()=>host.City.Gateway.Snapshot().BastionLevel==level && host.PlayerCamera==camera);
                        }
                    }
                } finally {camera.targetTexture=prior;camera.aspect=aspect;orientation.Release();Object.DestroyImmediate(orientation);}
            }
        }
