using System;
using System.Linq;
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

    private nint FindRenderTarget()
    {
        if (scanner.ScanAllText(RenderCall).Count()!=1) return 0;
        var target=scanner.ScanText(RenderCall);
        var offset=target-scanner.TextSectionBase;
        return offset>=0 && offset<scanner.TextSectionSize ? target : 0;
    }

    private bool EnableStretchRender()
    {
        renderGate.Cancel();
        if (renderHook==null)
        {
            var target=FindRenderTarget();
            if (target==0) return false;
            renderHook=interop.HookFromAddress<RenderDelegate>(target,BeforeRender);
        }
        if (!renderHook.IsEnabled) renderHook.Enable();
        return true;
    }

    private void PrepareRenderFrame()
    {
        renderGate.Cancel();
        var now=Environment.TickCount64;
        if (stretch!=null && now-stretchStart>=StretchClip.Duration*1000)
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
        catch (Exception) { renderGate.Cancel(); stretch=null; stretchStatus="Stretch stopped during rendering."; }
        return original(a1,a2,a3,a4);
    }
}
