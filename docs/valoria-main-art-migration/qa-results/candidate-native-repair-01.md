# Native certification repairs

Source candidate 42040ed11c387e8cdd9c383e7e2e13e85661aa14, run 46322905082.

- Training contact shadow lacked CanvasRenderer; add the required noninteractive renderer before its Graphic. No control or layout change.
- Three adapted navigation textures (resources, army, heroes) were empty medallions. Restore their full semantic artwork, with the exact same Git blobs in both frozen source branches. No equivalent complete Corona adaptation was established. Preserve imported metadata, hit targets and actions; reconcile manifest with actual bytes.
- These corrections are not yet native-certified. No approval, merge or release.
