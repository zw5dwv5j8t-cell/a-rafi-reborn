using System;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;

namespace ARafiReborn;

public sealed partial class Plugin
{
    // Same render boundary as Aether-Tools/CustomizePlus HookingService (44d25415).
    private const string RenderCall = "E8 ?? ?? ?? ?? 48 81 C3 ?? ?? ?? ?? BF ?? ?? ?? ?? 33 ED";
    private delegate nint RenderDelegate(nint a1, nint a2, nint a3, int a4);
    private readonly ISigScanner scanner;
    private readonly IGameInteropProvider interop;
    private readonly StretchRenderGate renderGate=new();
    private Hook<RenderDelegate>? renderHook;

    private int renderCalls, otherThreads;

    private string FindRenderTarget(out nint target)
    {
        target=0;
        var matches=scanner.ScanAllText(RenderCall).Length;
        if (matches==1) scanner.TryScanText(RenderCall,out target);
        return RenderLookup.Validate(matches,target,scanner.Module.BaseAddress,
            scanner.TextSectionOffset,scanner.TextSectionSize);
    }

    private string EnableStretchRender()
    {
        renderGate.Cancel();
        if (renderHook==null)
        {
            var error=FindRenderTarget(out var target);
            if (error.Length!=0) return error;
            renderHook=interop.HookFromAddress<RenderDelegate>(target,BeforeRender);
        }
        if (!renderHook.IsEnabled) renderHook.Enable();
        return "";
    }

    private void PrepareRenderFrame()
    {
        renderGate.Cancel();
        var now=Environment.TickCount64;
        if (stretch!=null && (shared==null ? now-stretchStart>=stretch.Length*1000 : stretchFrames==0 && now-stretchStart>=3000))
            EndStretch(stretchFrames==0 ? "No eligible render callbacks on the framework thread." : "Test ended.");
        if (stretch!=null)
            renderGate.Arm(Environment.CurrentManagedThreadId,now);
        else if (renderHook?.IsEnabled==true)
            renderHook.Disable();
    }

    private nint BeforeRender(nint a1, nint a2, nint a3, int a4)
    {
        var original=renderHook!.OriginalDisposeSafe;
        try
        {
            System.Threading.Interlocked.Increment(ref renderCalls);
            if (!framework.IsInFrameworkUpdateThread)
                System.Threading.Interlocked.Increment(ref otherThreads);
            if (renderGate.Take(Environment.CurrentManagedThreadId,Environment.TickCount64) && stretch!=null)
                UpdateStretch();
        }
        catch (Exception) { EndStretch("Stopped during rendering."); }
        return original(a1,a2,a3,a4);
    }
}
