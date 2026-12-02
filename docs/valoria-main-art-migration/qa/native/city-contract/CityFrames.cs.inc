        // Retain the original two-frame trace; observe natural motion
        // separately. No call to Focus, layout forcing, or camera assignment.
        static void ObserveBastionIVFocus(string phase, Camera camera, global::Eldoria.Presentation.WorldHotspot spot) {
            var field=typeof(ValoriaIntegratedWorld).GetField("focusRequest",BindingFlags.Instance|BindingFlags.NonPublic);
            Need(field!=null,"Missing production focus version");
            Rect projected,visible;
            bool framed=host.IsTargetFramed(spot.gameObject,out projected,out visible);
            Debug.Log("VALORIA_CITY_FIXTURE_TRACE phase="+phase+" frame="+Time.frameCount+
                " t="+Time.realtimeSinceStartup.ToString("F6",System.Globalization.CultureInfo.InvariantCulture)+
                " version="+field.GetValue(host)+" selected="+host.Selected+
                " pose="+camera.transform.position.ToString("F6")+
                " zoom="+camera.orthographicSize.ToString("F6",System.Globalization.CultureInfo.InvariantCulture)+
                " projected="+projected.ToString("F6")+" viewport="+visible.ToString("F6")+" framed="+framed);
        }
        // Observe the natural coroutine, never invoke Focus or force the layout.
        // A fixed two-frame sleep can race with a viewport-triggered replacement
        // request; require the latest request to have actually run before capture.
        static int CityFocusVersion(string name) {
            var field=typeof(ValoriaIntegratedWorld).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);
            Need(field!=null,"Missing disposable focus observation field "+name);
            return (int)field.GetValue(host);
        }
        static bool CityFocusCompleted() {
            int version=CityFocusVersion("focusRequest");
            return CityFocusVersion("qaFocusEnqueuedVersion")==version &&
                CityFocusVersion("qaFocusCompletedVersion")==version;
        }
        // ReloadForProbe replaces the gateway, not the camera. Preserve and
        // observe the real selected-building rotation before closing its sheet;
        // never let that old selection dispatch focus into a different save.
        static void ObserveCityTransition(string phase, int width, int level, Camera camera) {
            var culture=System.Globalization.CultureInfo.InvariantCulture;
            var p=camera.transform.position;
            Debug.Log("VALORIA_CITY_TRANSITION phase="+phase+" width="+width+" level="+level+
                " frame="+Time.frameCount+" selected="+(host.Selected??"")+
                " version="+CityFocusVersion("focusRequest")+
                " enqueued="+CityFocusVersion("qaFocusEnqueuedVersion")+
                " completed="+CityFocusVersion("qaFocusCompletedVersion")+
                " x="+p.x.ToString("R",culture)+" y="+p.y.ToString("R",culture)+" z="+p.z.ToString("R",culture)+
                " zoom="+camera.orthographicSize.ToString("R",culture)+" aspect="+camera.aspect.ToString("R",culture));
        }
        static System.Collections.IEnumerator AwaitCityTransition(string phase,int width,int level,Camera camera) {
            string selected=host.Selected??"";
            int stable=0,lastVersion=-1;
            var lastPose=camera.transform.position;
            var lastProjection=camera.projectionMatrix;
            float deadline=Time.realtimeSinceStartup+3f;
            // Keep observing across the production .25s visual-sync interval.
            float earliest=Time.realtimeSinceStartup+.5f;
            while((stable<3 || Time.realtimeSinceStartup<earliest)&&Time.realtimeSinceStartup<deadline) {
                yield return null;
                Need(host.PlayerCamera==camera && !host.InWorld && (host.Selected??"")==selected,
                    "Unexpected selection/camera during "+phase);
                int version=CityFocusVersion("focusRequest");
                bool pending=CityFocusVersion("qaFocusEnqueuedVersion")==version &&
                    CityFocusVersion("qaFocusCompletedVersion")!=version;
                bool unchanged=version==lastVersion && camera.transform.position.Equals(lastPose) &&
                    camera.projectionMatrix.Equals(lastProjection);
                stable=!pending && unchanged?stable+1:0;
                lastVersion=version;lastPose=camera.transform.position;lastProjection=camera.projectionMatrix;
            }
            Need(stable>=3 && Time.realtimeSinceStartup>=earliest,"Camera transition did not settle: "+phase);
            ObserveCityTransition(phase,width,level,camera);
        }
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
                    ObserveCityTransition("before-reflow",size.x,0,camera);
                    ui.Reflow(size.x,size.y);
                    ObserveCityTransition("after-reflow",size.x,0,camera);
                    var rotated=AwaitCityTransition("rotation-settled",size.x,0,camera);
                    while(rotated.MoveNext())yield return rotated.Current;
                    for(int level=1;level<=5;level++) {
                        ObserveCityTransition("before-close",size.x,level,camera);
                        ui.SelectBuilding("");
                        yield return null;
                        Need(string.IsNullOrEmpty(host.Selected) && string.IsNullOrEmpty(ui.SelectedBuildingId),
                            "Production close did not clear selection before reload");
                        var closed=AwaitCityTransition("closed-before-reload",size.x,level,camera);
                        while(closed.MoveNext())yield return closed.Current;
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
                        host.City.ReloadForProbe();
                        ObserveCityTransition("after-reload",size.x,level,camera);
                        yield return new WaitForSecondsRealtime(.5f);
                        for(int page=0;page<40&&host.Hud.NarrativeOpen;page++){host.Hud.Modal.Extra.onClick.Invoke();yield return null;}
                        Need(!host.InWorld && !host.Hud.NarrativeOpen && host.PlayerCamera==camera,"City fixture could not settle");
                        Need(string.IsNullOrEmpty(host.Selected) && string.IsNullOrEmpty(ui.SelectedBuildingId),
                            "Reload unexpectedly restored a building selection");
                        var reloaded=AwaitCityTransition("reload-settled",size.x,level,camera);
                        while(reloaded.MoveNext())yield return reloaded.Current;
                        foreach(var id in new[]{"overview","bastion","sawmill","barracks","granary","stoneworks"}) {
                            ui.SelectBuilding("");yield return null;
                            var spot=id=="overview"?null:host.FindTarget(id);
                            var colliders=spot?spot.GetComponents<Collider>():Array.Empty<Collider>();
                            bool available=spot && spot.isActiveAndEnabled && colliders.Any(c=>c.enabled);
                            bool trace=level==4&&size.x==844&&id=="bastion"&&available;
                            if(trace)ObserveBastionIVFocus("before-select",camera,spot);
                            if(available)Need(host.Select(spot.Id),"Canonical selection refused a city target "+id);
                            if(trace)ObserveBastionIVFocus("selected",camera,spot);
                            yield return null;
                            if(trace)ObserveBastionIVFocus("frame-1",camera,spot);
                            yield return null;
                            if(trace)ObserveBastionIVFocus("frame-2",camera,spot);
                            var expected=available?(id=="barracks" && state.BarracksLevel>0?"upgrade-barracks":id):"";
                            Need((host.Selected??"")==expected && (ui.SelectedBuildingId??"")==expected,
                                "City selection disagrees with production dispatch");
                            if(available) {
                                float focusDeadline=Time.realtimeSinceStartup+2f;
                                int stableFrames=0,lastVersion=-1;
                                while(stableFrames<3 && Time.realtimeSinceStartup<focusDeadline) {
                                    yield return null;
                                    Need(host.Selected==expected && ui.SelectedBuildingId==expected && host.PlayerCamera==camera,
                                        "Selection/camera changed while awaiting natural focus "+id);
                                    int version=CityFocusVersion("focusRequest");
                                    stableFrames=CityFocusCompleted()?(version==lastVersion?stableFrames+1:1):0;
                                    lastVersion=version;
                                }
                                Need(stableFrames>=3 && CityFocusCompleted(),
                                    "Natural focus did not complete and settle: "+level+"/"+id+"/"+size.x);
                                Debug.Log("VALORIA_CITY_FOCUS_SETTLED state="+level+"/"+id+"/"+size.x+
                                    " frame="+Time.frameCount+" version="+lastVersion);
                            }
                            Capture(ui,frames,"contract-"+level+"-"+id,size.x,size.y,
                                ()=>host.City.Gateway.Snapshot().BastionLevel==level && host.PlayerCamera==camera);
                            if(available)Need(CityFocusCompleted(),
                                "New focus request during capture: "+level+"/"+id+"/"+size.x);
                            if(trace) {
                                ObserveBastionIVFocus("after-original-capture",camera,spot);
                                float deadline=Time.realtimeSinceStartup+.75f;
                                int framesObserved=0;
                                do {
                                    yield return null;
                                    Need(host.Selected=="bastion"&&host.PlayerCamera==camera,"Selection changed during passive focus observation");
                                    ObserveBastionIVFocus("natural-"+(++framesObserved),camera,spot);
                                } while(Time.realtimeSinceStartup<deadline && framesObserved<240);
                                ObserveBastionIVFocus("end",camera,spot);
                            }
                        }
                    }
                } finally {camera.targetTexture=prior;camera.aspect=aspect;orientation.Release();Object.DestroyImmediate(orientation);}
            }
        }
