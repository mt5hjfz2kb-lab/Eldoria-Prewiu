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
                " zoom="+camera.orthographicSize.ToString("R",culture)+" aspect="+camera.aspect.ToString("R",culture)+
                " screenWidth="+UnityEngine.Screen.width+" screenHeight="+UnityEngine.Screen.height);
        }
        static System.Collections.IEnumerator AwaitCityTransition(string phase,int width,int level,Camera camera) {
            string selected=host.Selected??"";
            int stable=0,lastVersion=-1,frames=0,poseChanges=0,projectionChanges=0,versionChanges=0,pendingFrames=0;
            var lastPose=camera.transform.position;
            var lastRotation=camera.transform.rotation;
            var lastProjection=camera.projectionMatrix;
            var lastRaw=camera.nonJitteredProjectionMatrix;
            int rawChanges=0;
            // Keep the exact numerical condition. Allow the slow software/editor
            // frame loop to produce observations, not a larger spatial tolerance.
            float deadline=Time.realtimeSinceStartup+30f;
            // Keep observing across the production .25s visual-sync interval.
            float earliest=Time.realtimeSinceStartup+.5f;
            while((stable<3 || Time.realtimeSinceStartup<earliest)&&Time.realtimeSinceStartup<deadline) {
                yield return null;
                Need(host.PlayerCamera==camera && !host.InWorld && (host.Selected??"")==selected,
                    "Unexpected selection/camera during "+phase);
                int version=CityFocusVersion("focusRequest");
                bool pending=CityFocusVersion("qaFocusEnqueuedVersion")==version &&
                    CityFocusVersion("qaFocusCompletedVersion")!=version;
                frames++;
                bool samePose=camera.transform.position.Equals(lastPose) && camera.transform.rotation.Equals(lastRotation);
                bool sameProjection=camera.projectionMatrix.Equals(lastProjection);
                if(!samePose)poseChanges++;
                if(!sameProjection)projectionChanges++;
                if(!camera.nonJitteredProjectionMatrix.Equals(lastRaw))rawChanges++;
                if(version!=lastVersion)versionChanges++;
                if(pending)pendingFrames++;
                bool unchanged=version==lastVersion && samePose && sameProjection;
                stable=!pending && unchanged?stable+1:0;
                lastVersion=version;lastPose=camera.transform.position;lastRotation=camera.transform.rotation;
                lastProjection=camera.projectionMatrix;lastRaw=camera.nonJitteredProjectionMatrix;
                Need(UnityEngine.Screen.width==width && UnityEngine.Screen.height==(width==390?844:390),
                    "Editor viewport changed while observing "+phase);
            }
            Need(stable>=3 && Time.realtimeSinceStartup>=earliest,
                "Camera transition did not settle: "+phase+" frames="+frames+" stable="+stable+
                " poseChanges="+poseChanges+" projectionChanges="+projectionChanges+" nonJitteredChanges="+rawChanges+
                " versionChanges="+versionChanges+" pendingFrames="+pendingFrames+
                " screen="+UnityEngine.Screen.width+"x"+UnityEngine.Screen.height+" aspect="+camera.aspect);

            ObserveCityTransition(phase,width,level,camera);
        }
        // The Windows runner has no interactive editor desktop. Apply the fixed
        // Game view size to its native host and lay it out before polling Screen.
        // Screen, targetDisplay, and the camera backbuffer must agree independently.
        static EditorWindow OpenCityGameView() {
            var gameViewType=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView",true);
            var view=EditorWindow.GetWindow(gameViewType);
            view.Show();
            view.Focus();
            return view;
        }
        static System.Collections.IEnumerator ResizeCityGameView(Vector2Int size, Camera camera) {
            Need(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null,
                "City capture needs a real graphics device");
            var view=OpenCityGameView();
            var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
            var parentField=typeof(EditorWindow).GetField("m_Parent",flags);
            var parent=parentField?.GetValue(view);
            var repaint=parent?.GetType().GetMethod("RepaintImmediately",flags);
            Need(parent!=null && repaint!=null,"Missing native GameView host in city capture");
            PlayModeWindow.SetCustomRenderingResolution((uint)size.x,(uint)size.y,"Eldoria PR201 QA");
            var nativeDeadline=Time.realtimeSinceStartup+30f;
            int attempts=0,stable=0;
            uint selectedWidth=0,selectedHeight=0;
            var display=Display.displays[camera.targetDisplay];
            do {
                if(attempts==0 || attempts%12==0) {
                    view.Repaint();
                    repaint.Invoke(parent,null);
                }
                EditorApplication.QueuePlayerLoopUpdate();
                yield return null;
                attempts++;
                PlayModeWindow.GetRenderingResolution(out selectedWidth,out selectedHeight);
                bool actual=selectedWidth==size.x && selectedHeight==size.y &&
                    UnityEngine.Screen.width==size.x && UnityEngine.Screen.height==size.y &&
                    display.renderingWidth==size.x && display.renderingHeight==size.y &&
                    !camera.targetTexture && camera.pixelWidth==size.x && camera.pixelHeight==size.y;
                stable=actual?stable+1:0;
            } while(stable<3 && Time.realtimeSinceStartup<nativeDeadline);
            var report="requested="+size.x+"x"+size.y+" selected="+selectedWidth+"x"+selectedHeight+
                " screen="+UnityEngine.Screen.width+"x"+UnityEngine.Screen.height+
                " display="+display.renderingWidth+"x"+display.renderingHeight+
                " camera="+camera.pixelWidth+"x"+camera.pixelHeight+" stable="+stable+" attempts="+attempts;
            Debug.Log("VALORIA_CITY_NATIVE_VIEW "+report);
            Need(stable>=3,"Unity GameView did not deliver the requested live backbuffer: "+report);
        }
        // A genuine narrative may open after reload or world entry. Advance
        // only its actual visible control through the live EventSystem.
        // Never resize, hide the modal, bypass input, or dismiss another modal.
        static System.Collections.IEnumerator DrainCityNarrative(Vector2Int size) {
            for(int page=0;page<40 && host.Hud.NarrativeOpen;page++) {
                Canvas.ForceUpdateCanvases();
                var button=host.Hud.Modal.Extra;
                Need(button && button.isActiveAndEnabled && button.IsInteractable(),
                    "Narrative continuation is unavailable in the actual Game view");
                var canvas=button.GetComponentInParent<Canvas>().rootCanvas;
                var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                var rect=(RectTransform)button.transform;
                var point=RectTransformUtility.WorldToScreenPoint(camera,rect.TransformPoint(rect.rect.center));
                Need(point.x>=0 && point.x<size.x && point.y>=0 && point.y<size.y,
                    "Narrative continuation outside actual viewport");
                var system=EventSystem.current;
                Need(system && system.isActiveAndEnabled,"No active narrative EventSystem");
                var data=new PointerEventData(system){position=point,pressPosition=point,pointerId=-1,
                    button=PointerEventData.InputButton.Left,eligibleForClick=true};
                var hits=new List<RaycastResult>();
                system.RaycastAll(data,hits);
                Need(hits.Count>0,"No pointer hit at narrative continuation");
                var owner=button.gameObject;var first=hits[0].gameObject;
                Need(ExecuteEvents.GetEventHandler<IPointerClickHandler>(first)==owner &&
                    ExecuteEvents.GetEventHandler<IPointerDownHandler>(first)==owner &&
                    ExecuteEvents.GetEventHandler<IPointerUpHandler>(first)==owner,
                    "Narrative continuation intercepted by "+first.name);
                data.pointerCurrentRaycast=data.pointerPressRaycast=hits[0];
                data.pointerPress=owner;data.rawPointerPress=first;
                Need(ExecuteEvents.Execute(owner,data,ExecuteEvents.pointerDownHandler),"Narrative down failed");
                hits.Clear();system.RaycastAll(data,hits);
                Need(button && button.isActiveAndEnabled && button.IsInteractable() && hits.Count>0 &&
                    ExecuteEvents.GetEventHandler<IPointerUpHandler>(hits[0].gameObject)==owner &&
                    ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject)==owner,
                    "Narrative continuation lost input before release");
                data.pointerCurrentRaycast=hits[0];
                Need(ExecuteEvents.Execute(owner,data,ExecuteEvents.pointerUpHandler) &&
                    ExecuteEvents.Execute(owner,data,ExecuteEvents.pointerClickHandler),"Narrative continuation click failed");
                Debug.Log("VALORIA_CITY_NARRATIVE_INPUT viewport="+size.x+"x"+size.y+" page="+page);
                yield return null;
            }
            Need(!host.Hud.NarrativeOpen,"Narrative still blocks the actual city view");
            Need(UnityEngine.Screen.width==size.x && UnityEngine.Screen.height==size.y,
                "Narrative changed the live viewport");
        }
        static System.Collections.IEnumerator VerifyWorldCityEntry(BreachWatchHud ui, Vector2Int size) {
            var cityCamera=host.PlayerCamera;
            var resizing=ResizeCityGameView(size,cityCamera);
            while(resizing.MoveNext())yield return resizing.Current;
            ui.SelectBuilding("");
            host.TrySetWorld(true);
            float deadline=Time.realtimeSinceStartup+60f;
            while(!host.InWorld && Time.realtimeSinceStartup<deadline)yield return null;
            Need(host.InWorld && host.WorldCamera.enabled,"World entry unavailable for city return");
            host.WorldNavigation.SetZoomLevel(1,true);
            yield return new WaitForSecondsRealtime(.5f);
            var narrative=DrainCityNarrative(size);
            while(narrative.MoveNext())yield return narrative.Current;
            Need(host.InWorld && host.WorldCamera.enabled,"Narrative changed the world entry");
            Canvas.ForceUpdateCanvases();
            var label=ui.NativeCanvas.GetComponentsInChildren<BuildingLabel>(false)
                .Single(x=>x.name=="Guidance valoria-map-city");
            var button=label.Select;
            Need(label.Label && label.Label.isActiveAndEnabled &&
                label.Label.text==(host.English?"Enter Valoria":"Entrar en Valoria") &&
                button && button.isActiveAndEnabled && button.IsInteractable(),"City entry label unavailable");
            var canvas=button.GetComponentInParent<Canvas>().rootCanvas;
            var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            var rect=(RectTransform)button.transform;
            var point=RectTransformUtility.WorldToScreenPoint(camera,rect.TransformPoint(rect.rect.center));
            Need(point.x>=0 && point.x<size.x && point.y>=0 && point.y<size.y,"City entry outside viewport");
            var system=EventSystem.current;
            Need(system && system.isActiveAndEnabled,"No active city entry EventSystem");
            var data=new PointerEventData(system){position=point,pressPosition=point,pointerId=-1,
                button=PointerEventData.InputButton.Left,eligibleForClick=true};
            var hits=new List<RaycastResult>();
            system.RaycastAll(data,hits);
            Need(hits.Count>0,"No pointer hit at the city label");
            var first=hits[0].gameObject;
            var owner=button.gameObject;
            foreach(var hit in hits.Take(6)){
                var clicked=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject);
                var ancestor=hit.gameObject.GetComponentInParent<BuildingLabel>();
                Debug.Log("VALORIA_ENTRY_HIT level="+host.City.Gateway.Snapshot().BastionLevel+
                    " viewport="+size+" point="+point+" object="+hit.gameObject.name+
                    " label="+(ancestor?ancestor.name:"-")+" handler="+(clicked?clicked.name:"-")+
                    " expected="+(clicked==owner)+" depth="+hit.depth);
            }
            Need(ExecuteEvents.GetEventHandler<IPointerClickHandler>(first)==owner &&
                ExecuteEvents.GetEventHandler<IPointerDownHandler>(first)==owner &&
                ExecuteEvents.GetEventHandler<IPointerUpHandler>(first)==owner,
                "City label intercepted at "+size+" by "+first.name);
            data.pointerCurrentRaycast=data.pointerPressRaycast=hits[0];
            data.pointerPress=owner;data.rawPointerPress=first;
            Need(ExecuteEvents.Execute(owner,data,ExecuteEvents.pointerDownHandler) &&
                ExecuteEvents.Execute(owner,data,ExecuteEvents.pointerUpHandler) &&
                ExecuteEvents.Execute(owner,data,ExecuteEvents.pointerClickHandler),"City entry pointer sequence failed");
            yield return null;
            Need(!host.InWorld && !host.WorldRoot.activeSelf && !host.WorldCamera.enabled &&
                host.PlayerCamera==cityCamera && cityCamera.enabled,"City entry did not restore the playable city");
            Debug.Log("VALORIA_CITY_ENTRY_OK viewport="+size.x+"x"+size.y);
        }
        // Separate direct-touch check after the existing city captures. A real
        // InputSystem gesture must traverse the production presenter's input gate
        // and hotspot picker; a direct call to host.Select would not prove this.
        static System.Collections.IEnumerator VerifyDirectBarracksTouch(BreachWatchHud ui, Vector2Int size) {
            var camera=host.PlayerCamera;
            Need(host.City.Gateway.Snapshot().BastionLevel==2 && !host.InWorld &&
                string.IsNullOrEmpty(host.Selected) && string.IsNullOrEmpty(ui.SelectedBuildingId),
                "Direct Cuartel II check requires a real unselected city");
            Need(UnityEngine.Screen.width==size.x && UnityEngine.Screen.height==size.y,
                "Direct Cuartel II check requires the live viewport");
            var spot=host.FindTarget("barracks");
            Need(spot && spot.isActiveAndEnabled && spot.GetComponents<Collider>().Any(c=>c.enabled),
                "Cuartel II has no active canonical hotspot");
            Rect projected,visible;
            bool framed=host.IsTargetFramed(spot.gameObject,out projected,out visible);
            var point=new Vector2(projected.center.x*size.x,projected.center.y*size.y);
            var presenter=host.City.Presenter;
            var gate=presenter.GetType().GetMethod("IsPointerOverInteractiveUi",
                BindingFlags.Instance|BindingFlags.NonPublic);
            Need(gate!=null,"Missing production input gate for direct Cuartel II check");
            bool inside=camera.pixelRect.Contains(point);
            var picked=inside?host.Pick(point):null;
            bool blocked=inside && (bool)gate.Invoke(presenter,new object[]{point});
            Debug.Log("VALORIA_BARRACKS_DIRECT_PREFLIGHT viewport="+size.x+"x"+size.y+
                " point="+point.ToString("F6")+" framed="+framed+" inside="+inside+
                " picked="+(picked?picked.Id:"<null>")+" uiBlocked="+blocked+
                " projected="+projected.ToString("F6")+" visible="+visible.ToString("F6"));
            // Do not inject a tap that would activate some unrelated HUD control.
            // No search for a convenient tiny alternate point, no camera change.
            Need(inside && !blocked && picked==spot,
                "Painted centre of Cuartel II cannot receive direct touch at "+size.x+"x"+size.y);
            var touch=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>();
            try {
                touch.MakeCurrent();
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(touch,
                    new UnityEngine.InputSystem.LowLevel.TouchState {
                        touchId=1,position=point,phase=UnityEngine.InputSystem.TouchPhase.Began
                    });
                yield return null;
                yield return null;
                Need(touch.primaryTouch.press.isPressed && string.IsNullOrEmpty(host.Selected),
                    "Direct Cuartel II touch down did not reach the live InputSystem");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(touch,
                    new UnityEngine.InputSystem.LowLevel.TouchState {
                        touchId=1,position=point,phase=UnityEngine.InputSystem.TouchPhase.Ended
                    });
                for(int frame=0;frame<6 && host.Selected!="upgrade-barracks";frame++)yield return null;
                Need(!touch.primaryTouch.press.isPressed &&
                    host.Selected=="upgrade-barracks" && ui.SelectedBuildingId=="upgrade-barracks",
                    "Direct Cuartel II touch did not open the production building selection");
                Debug.Log("VALORIA_BARRACKS_DIRECT_TOUCH_OK viewport="+size.x+"x"+size.y+
                    " frame="+Time.frameCount+" point="+point.ToString("F6"));
            } finally {UnityEngine.InputSystem.InputSystem.RemoveDevice(touch);}
        }
        static System.Collections.IEnumerator CityContractFrames() {
            var ui=BreachWatchHud.Install(host);
            Need(ui && ui.ProductionPresentation && ui.IndependentCanvas && ui.LegacyPresentationHidden,
                "Cannot observe city without its actual production HUD");
            var root=Path.Combine(Environment.GetEnvironmentVariable("VALORIA_MIGRATION_OUTPUT"),"city-contract");
            var frames=Path.Combine(root,"fixture");Directory.CreateDirectory(frames);
            var original=JsonUtility.ToJson(host.City.Gateway.Snapshot());
            // Use an actual Game-view resize, not a synthetic render target
            // competing with the 640x480 Screen inputs to production LateUpdate.
            // Select the editor Game View resolution and wait for the gameplay Screen to match.
            int initialWidth=UnityEngine.Screen.width,initialHeight=UnityEngine.Screen.height;
            try {
            foreach(var size in new[]{new Vector2Int(390,844),new Vector2Int(844,390)}) {
                var camera=host.PlayerCamera;
                {
                    ObserveCityTransition("before-resize",size.x,0,camera);
                    var resizing=ResizeCityGameView(size,camera);
                    while(resizing.MoveNext()) {
                        yield return resizing.Current;
                        Need(host.PlayerCamera==camera && !host.InWorld,"Camera changed during viewport resize");
                    }
                    ObserveCityTransition("resize-observed",size.x,0,camera);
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
                        var narrative=DrainCityNarrative(size);
                        while(narrative.MoveNext())yield return narrative.Current;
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
                            var captureNarrative=DrainCityNarrative(size);
                            while(captureNarrative.MoveNext())yield return captureNarrative.Current;
                            Need((host.Selected??"")==expected && (ui.SelectedBuildingId??"")==expected &&
                                host.PlayerCamera==camera && !host.InWorld,
                                "Narrative changed the canonical selected city target");
                            Need(UnityEngine.Screen.width==size.x && UnityEngine.Screen.height==size.y,
                                "Real viewport missing before city capture");
                            var poseBefore=camera.transform.position;
                            var rotationBefore=camera.transform.rotation;
                            float zoomBefore=camera.orthographicSize,aspectBefore=camera.aspect;
                            Capture(ui,frames,"contract-"+level+"-"+id,size.x,size.y,
                                ()=>host.City.Gateway.Snapshot().BastionLevel==level && host.PlayerCamera==camera);
                            Need(camera.transform.position.Equals(poseBefore) && camera.transform.rotation.Equals(rotationBefore)
                                && camera.orthographicSize.Equals(zoomBefore) && camera.aspect.Equals(aspectBefore),
                                "Screenshot writer changed live camera framing: "+level+"/"+id+"/"+size.x);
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
                }
            }
            foreach(var size in new[]{new Vector2Int(390,844),new Vector2Int(844,390)}) {
                var visit=VerifyWorldCityEntry(ui,size);
                while(visit.MoveNext())yield return visit.Current;
            }
            // Restore a disposable II fixture only after all original captures
            // and world-entry checks. Use the existing real world-return path to
            // get the city camera naturally; do not reposition it for this test.
            var directState=JsonUtility.FromJson<PlayerState>(original);
            directState.BastionLevel=2;
            directState.SawmillLevel=directState.BarracksLevel=2;
            directState.ChapterThree.GranaryLevel=directState.ChapterThree.StoneworksLevel=0;
            directState.ScoutDefeated=directState.EngendroDefeated=directState.JourneyComplete=false;
            directState.ChapterThree.LyraRecruited=directState.ChapterThree.FissureClosed=false;
            directState.ChapterThree.DevelopmentPriority="";
            foreach(var beat in new[]{"start","world","mark","barracks","secured","frontier-open","fissure-closed"})
                if(!directState.ChapterProgress.SeenNarrative.Contains(beat))directState.ChapterProgress.SeenNarrative.Add(beat);
            ui.SelectBuilding("");yield return null;
            new Eldoria.Infrastructure.FileStateStore(host.City.SaveFile).Save(directState);
            host.City.ReloadForProbe();
            yield return new WaitForSecondsRealtime(.5f);
            foreach(var size in new[]{new Vector2Int(390,844),new Vector2Int(844,390)}) {
                var visit=VerifyWorldCityEntry(ui,size);
                while(visit.MoveNext())yield return visit.Current;
                var direct=VerifyDirectBarracksTouch(ui,size);
                while(direct.MoveNext())yield return direct.Current;
                ui.SelectBuilding("");yield return null;
            }
            } finally {UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)initialWidth,(uint)initialHeight,"Eldoria PR201 QA");}
        }
