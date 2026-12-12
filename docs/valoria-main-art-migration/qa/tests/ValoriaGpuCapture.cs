#if UNITY_EDITOR_WIN
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Eldoria.MigrationQA
{
    // Used only in a second disposable Editor process, after collecting production frame timings.
    static class ValoriaGpuCapture
    {
        [Serializable] sealed class Receipt {
            public string source, state, device, api, unity, scene, target, captureStatus, captureSha256;
            public int width, height, maxOverdrawCount;
            public bool explicitCaptureDevice, graphicsMultiThreaded;
        }

        // ABI v1.0.0. LoadRenderDoc must have hooked D3D11 at process startup.
        // GetModuleHandle does not load libraries or inject into other processes.
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern IntPtr GetModuleHandleW(string name);
        [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
        static extern IntPtr GetProcAddress(IntPtr module, string function);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetApi(int version,out IntPtr table);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void SetPrefix(IntPtr utf8);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Start(IntPtr device,IntPtr window);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint End(IntPtr device,IntPtr window);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint Capturing();
        // ID3D11Resource inherits ID3D11DeviceChild, whose GetDevice
        // follows the three IUnknown entries. GetDevice adds one COM reference.
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void GetD3D11Device(IntPtr resource,out IntPtr device);
        static IntPtr TextureDevice(RenderTexture target) {
            if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Direct3D11)
                throw new InvalidOperationException("Explicit capture requires D3D11");
            var resource=target.GetNativeTexturePtr();
            if(resource==IntPtr.Zero)throw new InvalidOperationException("Camera texture has no native resource");
            var vtable=Marshal.ReadIntPtr(resource);
            var method=Marshal.ReadIntPtr(vtable,3*IntPtr.Size);
            var get=Marshal.GetDelegateForFunctionPointer<GetD3D11Device>(method);
            get(resource,out var device);
            if(device==IntPtr.Zero)throw new InvalidOperationException("Camera texture has no D3D11 device");
            return device;
        }
        static T Entry<T>(IntPtr api,int index) where T:Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(api,index*IntPtr.Size));

        static void RenderAndSave(Camera camera, RenderTexture target, string path) {
            var previous=RenderTexture.active;
            var pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try {
                camera.Render(); RenderTexture.active=target;
                // The synchronous readback also waits for this camera's real GPU work.
                pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                pixels.Apply(false,false);
                File.WriteAllBytes(path,pixels.EncodeToPNG());
            } finally { RenderTexture.active=previous; UnityEngine.Object.DestroyImmediate(pixels); }
        }
        static string PrivateCapture(Action render, RenderTexture target, string folder, Receipt receipt) {
            var module=GetModuleHandleW("renderdoc.dll");
            var symbol=module==IntPtr.Zero?IntPtr.Zero:GetProcAddress(module,"RENDERDOC_GetAPI");
            if (symbol==IntPtr.Zero) { render(); return "RENDERDOC_UNAVAILABLE"; }
            var get=Marshal.GetDelegateForFunctionPointer<GetApi>(symbol);
            if(get(10000,out var table)!=1 || table==IntPtr.Zero) { render(); return "API_UNAVAILABLE"; }
            var active=Entry<Capturing>(table,20);
            if(active()!=0) throw new InvalidOperationException("A graphics capture is already active");
            Directory.CreateDirectory(folder);
            var prefix=Path.Combine(folder,receipt.state);
            if(Directory.GetFiles(folder,receipt.state+"*.rdc").Length!=0)throw new IOException("Capture would overwrite a previous observation");
            var bytes=System.Text.Encoding.UTF8.GetBytes(prefix+"\0");
            var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            try { Entry<SetPrefix>(table,11)(pin.AddrOfPinnedObject()); }
            finally { pin.Free(); }
            // Null device/window selects an unspecified match if more than one
            // device exists (RenderDoc application API). Pin the real render
            // target's owning device; headless capture still has no window.
            var device=TextureDevice(target);
            uint ended=0;
            try {
                Entry<Start>(table,19)(device,IntPtr.Zero);
                if(active()==0) { render(); return "NO_D3D11_DEVICE_CAPTURED"; }
                receipt.explicitCaptureDevice=true;
                try {
                    render();
                    // GetNativeTexturePtr synchronizes Unity's render thread;
                    // retain the same device until readback commands are issued.
                    var observed=TextureDevice(target);
                    try {
                        if(observed!=device)
                            throw new InvalidOperationException("Camera changed D3D11 device during capture");
                    } finally { Marshal.Release(observed); }
                }
                finally { ended=Entry<End>(table,21)(device,IntPtr.Zero); }
            } finally { Marshal.Release(device); }
            var files=Directory.GetFiles(folder,receipt.state+"*.rdc");
            if(ended!=1||files.Length!=1) return "NO_UNAMBIGUOUS_CAPTURE";
            var canonical=prefix+".rdc";
            if(!string.Equals(files[0],canonical,StringComparison.OrdinalIgnoreCase))File.Move(files[0],canonical);
            using(var input=File.OpenRead(canonical))
            using(var hash=SHA256.Create())receipt.captureSha256=BitConverter.ToString(hash.ComputeHash(input)).Replace("-","").ToLowerInvariant();
            return "PRIVATE_D3D11_CAPTURE";
        }

        public static void Record(string state, Camera camera, RenderTexture target, string output) {
            var cfg=UniversalRenderPipelineDebugDisplaySettings.Instance.renderingSettings;
            if(cfg.overdrawMode!=DebugOverdrawMode.None) throw new InvalidOperationException("Production view already in overdraw debug mode");
            var oldCount=cfg.maxOverdrawCount;
            var report=new Receipt {source=Environment.GetEnvironmentVariable("GITHUB_SHA"),state=state,width=target.width,height=target.height,
                scene=camera.gameObject.scene.path,unity=UnityEngine.Application.unityVersion,device=SystemInfo.graphicsDeviceName,
                api=SystemInfo.graphicsDeviceType.ToString(),target=target.name,maxOverdrawCount=16,
                graphicsMultiThreaded=SystemInfo.graphicsMultiThreaded};
            var folder=Environment.GetEnvironmentVariable("VALORIA_QA_PRIVATE_RDC");
            if(string.IsNullOrEmpty(folder))throw new InvalidOperationException("Private capture destination missing");
            report.captureStatus=PrivateCapture(()=>RenderAndSave(camera,target,Path.Combine(output,state+"-production.png")),target,folder,report);
            try {
                cfg.maxOverdrawCount=report.maxOverdrawCount;
                cfg.overdrawMode=DebugOverdrawMode.All;
                RenderAndSave(camera,target,Path.Combine(output,state+"-urp-overdraw.png"));
            } finally { cfg.overdrawMode=DebugOverdrawMode.None; cfg.maxOverdrawCount=oldCount; }
            File.WriteAllText(Path.Combine(output,state+".json"),JsonUtility.ToJson(report,true));
        }
    }
}
#endif
