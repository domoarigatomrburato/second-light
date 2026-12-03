using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>
/// A golden line per line kind of the ReShade, feed, helper and bridge readers (diagnosis.md, "Fixtures", "A golden log per line
/// kind"), and the look-alike each must not read. A line from the corpus names its case; a kind no corpus log carries is spelled
/// from the reference source that reads it.
/// </summary>
[TestClass]
public sealed class ReaderKindTests
{
    private static readonly string[] _readers = [ReshadeLog.Reader, FeedLog.Reader, HostLog.Reader, BridgeLog.Reader];

    // (kind, line, where it comes from)
    private static readonly (string Kind, string Line, string Source)[] _golden =
    [
        ("reshade.started", "18:11:40:500 [19340] | INFO  | Initializing crosire's ReShade version '6.4.1' (64-bit) loaded from \"C:\\Games\\X\\dxgi.dll\" into \"C:\\Games\\X\\x.exe\" ...", "model.py:306"),
        ("reshade.addon-registered", "18:11:40:870 [19340] | INFO  | Registered add-on \"DLSS 5 Feed 0.13.1-beta.1\" v0.13.1.0 using ReShade API version 20.", "013"),
        ("reshade.proxy-loaded", "09:00:00:000 [ 100] | INFO  | Initializing crosire's ReShade version '6.4.1' (32-bit) loaded from 'F:\\Games\\Dark Messiah\\d3d9.dll' into 'F:\\Games\\Dark Messiah\\mm.exe' ...", "chain.py:1283"),
        ("reshade.d3d9-device", "09:12:40:239 [15468] | INFO  | Redirecting Direct3DCreate9(SDKVersion = 0x20) ...", "020"),
        ("reshade.create-swapchain", "18:11:41:655 [19340] | INFO  | Redirecting IDXGIFactory::CreateSwapChain(this = 0000013AEA1B66A0, pDevice = 0000013AE832FF70) ...", "013"),
        ("reshade.presenting", "09:00:01:000 [ 100] | INFO  | Presenting the first frame.", "chain.py:1372"),
        ("reshade.vulkan-swapchain", "09:00:01:000 [ 100] | INFO  | Redirecting vkCreateSwapchainKHR(device = 0000020A, pCreateInfo = 0000003C) ...", "chain.py:1373"),
        ("reshade.exiting", "19:36:28:681 [44720] | INFO  | Exiting ...", "074"),
        ("reshade.shader-failed", "14:07:56:671 [12384] | ERROR | Failed to compile 'D:\\SteamLibrary\\steamapps\\common\\R.U.S.E\\reshade-shaders\\Shaders\\DLSS5_Feed.fx':", "024"),
        ("reshade.hook-failed", "22:23:50:819 [16676] | ERROR | [DLSS 5 Neural Rendering] vtable::Hook(Failed to find NVSDK_NGX_D3D12_EvaluateFeature_C)", "017"),
        ("reshade.hooked", "13:20:14:652 [  992] | DEBUG | [DLSS 5 Neural Rendering] vtable::Hook(NVSDK_NGX_D3D12_EvaluateFeaturehooked (0x00007ffad8674470 ) (0x00007ffb10f8d8a8))", "1014"),
        ("reshade.untested-build", "18:11:41:338 [19340] | WARN  | [DLSS 5 Neural Rendering] DLSS5 Generic: signed runtime sha256 4B8D19BC3EFF58A084F5ECA7489C921501C203450169FB82FF4F649A4482BA05 (custom runtime accepted; untested build,", "013"),
        ("reshade.desktop-focus", "09:00:01:000 [ 100] | WARN  | The focus window is the desktop window; input is not captured.", "chain.py:1475"),
        ("reshade.voice", "22:23:45:000 [16676] | WARN  | [DLSS 5 Feed 0.13.1-beta.1] [DLSS 5 Feed] DLSS5_Feed.fx is not loaded (technique/textures missing) -- install it into reshade-shaders\\Shaders.", "017"),
        ("reshade.got-going", "18:11:40:870 [19340] | INFO  | Registered add-on \"DLSS 5 Feed 0.13.1-beta.1\" v0.13.1.0 using ReShade API version 20.", "013"),
        ("reshade.stamped", "19:36:28:681 [44720] | INFO  | Exiting ...", "074"),
        ("reshade.shutdown", "19:36:28:681 [44720] | INFO  | Exiting ...", "074"),
        ("reshade.nrpre", "09:40:49:045 [19316] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] hook 0 on NVSDK_NGX_D3D12_EvaluateFeature: OK  C:\\Program Files (x86)\\Steam\\steamapps\\common\\FORSPOKEN\\FORSPOKEN.exe", "154"),
        ("reshade.nrpre-settings", "21:27:04:257 [23104] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] settings loaded: enabled=1 cadence=1 codec=1 pw=1.000 knee=0.75", "390"),
        ("reshade.nrpre-hook", "09:40:49:045 [19316] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] hook 0 on NVSDK_NGX_D3D12_EvaluateFeature: OK  C:\\Program Files (x86)\\Steam\\steamapps\\common\\FORSPOKEN\\FORSPOKEN.exe", "154"),
        ("reshade.nrpre-create", "21:27:05:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] CreateFeature id=18 -> res=0x1", "routes.py:1074"),
        ("reshade.nrpre-snippet", "21:27:05:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] 2b: snippet route", "routes.py:1075"),
        ("reshade.nrpre-heartbeat", "21:27:10:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] HB #3 finalvalid=1 erfail=0 grfail=0 passthru=0 meas=1.25 valid=1 fromgame=1 net=1920x1080", "routes.py:1077"),
        ("reshade.nrpre-tick", "21:27:10:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] DIAG tick=600 run=598 skip=2", "routes.py:1084"),
        ("reshade.nrpre-evaluation", "21:27:10:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] eval feat=18 render_subrect=1280x720 in=1280x720 Output=2560x1440", "routes.py:1087"),
        ("reshade.nrpre-reset", "21:27:20:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] resetting state (new device)", "routes.py:1100"),
        ("reshade.uplift", "10:00:00:000 [ 100] | INFO  | [Uplift] Uplift 1.2.0 registered (ReShade API 18)", "chain.py:1781"),
        ("reshade.uplift-registered", "10:00:00:000 [ 100] | INFO  | [Uplift] Uplift 1.2.0 (32-bit) registered (ReShade API 18)", "routes.py:947"),
        ("reshade.uplift-other-nr", "10:00:00:000 [ 100] | WARN  | [Uplift] warning: OptiScaler is loaded and runs NR too", "routes.py:954"),
        ("reshade.uplift-game-ngx", "10:00:00:000 [ 100] | INFO  | [Uplift] NVIDIA's DLSS loaded nvngx_dlssnr.dll from the game's folder", "routes.py:969"),
        ("reshade.uplift-runtime-missing", "10:00:00:000 [ 100] | ERROR | [Uplift] nvngx_dlssnr.dll not found next to the add-on", "routes.py:983"),
        ("reshade.uplift-helper-failed", "10:00:00:000 [ 100] | ERROR | [Uplift] Uplift's 64-bit helper did not answer in 5 s", "routes.py:993"),
        ("reshade.uplift-could-not-start", "10:00:00:000 [ 100] | ERROR | [Uplift] Uplift could not start on this GPU (no NGX)", "routes.py:995"),
        ("reshade.uplift-ran", "10:00:00:000 [ 100] | INFO  | [Uplift] NR ran on the game's frame (1920x1080, 600 frames)", "routes.py:996"),
        ("reshade.uplift-switch", "10:00:00:000 [ 100] | INFO  | [Uplift] Enabled set to 1 in ReShade.ini", "routes.py:1020"),
        ("reshade.stopped", "22:23:52:628 [16676] | WARN  | [DLSS 5 Feed 0.13.1-beta.1] [DLSS 5 Feed] stopped: the DLSS evaluate crashed (the DLSS 5 add-on may be incompatible with this game/resolution). The game renders normally", "017"),
        ("feed.attached", "19:35:24.422  dlss5-feed 0.14.0-beta.5 (built Sep  7 2026 07:47:43) attached.", "074"),
        ("feed.addon", "15:35:08.101  [feed] DLSS 5 add-on: renodx-dlss5.addon64 v4.1.5 (file version 0.2026.828.517) -- v4.6+ (per-present rescan, lazy adoption, global hotkeys, upscaling latch) engine", "616"),
        ("feed.technique", "18:11:41.966  [feed] effects: DLSS5_Feed.fx technique MISSING, ColorInput MISSING, DLSS5_MV MISSING, DLSS5_Depth MISSING", "013"),
        ("feed.technique-found", "08:23:31.157  [feed32] effects: technique found, DLSS5_MV found, DLSS5_Depth found, DLSS5_MV_PROVIDER=3 (LumeniteFX Kernel) -> Lumenite_Kernel (enabled), depth reversed=1", "917"),
        ("feed.not-loaded", "18:11:41.966  DLSS5_Feed.fx is not loaded (technique/textures missing) -- install it into reshade-shaders\\Shaders.", "013"),
        ("feed.unresolved", "18:29:11.331  [feed] DLSS5_Feed.fx has not resolved yet (ReShade may still be compiling); waiting 10 s before calling it missing", "142"),
        ("feed.mv-provider", "08:23:31.157  [feed32] effects: technique found, DLSS5_MV found, DLSS5_Depth found, DLSS5_MV_PROVIDER=3 (LumeniteFX Kernel) -> Lumenite_Kernel (enabled), depth reversed=1", "917"),
        ("feed.mv-probe", "21:59:58.223  [feed] MV probe (centre 64x64, frame 33600): mean |mv| 0.032 px, max 0.31 px, 29% non-zero", "035"),
        ("feed.depth-probe", "21:59:58.223  [feed] Depth probe (4x 32x32, frame 33600): min 4.7816e-06, max 0.0015622, mean 0.000704508, variance 4.88e-07, 100% finite", "035"),
        ("feed.host-spawned", "01:20:34.841  [feed32] host spawned (pid 22520): \"C:\\Program Files (x86)\\Ubisoft\\Ubisoft Game Launcher\\games\\BiAHH\\Binaries\\host64\\dlss5-feed-host64.exe\" 47088", "482"),
        ("feed.host-connected", "08:23:37.232  [feed32] host connected in 6062 ms (protocol v11, Vulkan client)", "917"),
        ("feed.protocol-mismatch", "08:23:37.232  [feed32] the host speaks protocol v10, this add-on v11 -- install the matching pair", "chain.py:1629"),
        ("feed.late-registration", "19:18:06.745  [feed32] a new Vulkan device generation appeared, but ReShade rejected late add-on registration; will retry on the next device", "987"),
        ("feed.host-lost", "01:20:49.889  [feed32] host lost: pipe never appeared", "482"),
        ("feed.present-probe-zero", "04:42:30.430  [feed] present probe: 0 presents / 116 frames fed since the last rebase (0.00x), last swapchain image index 0", "252"),
        ("feed.kept-presenting", "04:42:39.941  [feed] present probe rebased: the feed was paused for 5296 ms and the game kept presenting; those presents are not surplus", "252"),
        ("feed.building", "19:44:22.181  [feed] building: 2560x1440 work resolution (100%) -> 2560x1440 backbuffer R8G8B8A8_UNORM (mv R16G16_FLOAT, depth R32_FLOAT, depth reversed=1, feature level 11_0)", "439"),
        ("feed.got-runtime", "18:11:41.966  [feed] effect runtime 0000013AF7DDAC80 initialised (device 0000013AEA4991B0, window class 'techland_game_class'; 1 runtime in this process)", "013"),
        ("feed.frame-delivered", "19:12:59.513  [feed] frame 23400 delivered (3840x2160, reset=0, same-device)", "045"),
        ("feed.first-frame-fed", "03:07:05.828  [feed32] first frame fed from thread 47744", "082"),
        ("feed.feed-rate", "21:59:57.431  [feed] 600 frames: feed CPU 2.46 ms/frame | frame interval 7.06 ms (141.7 fps) | feed CPU is 35% of the frame", "035"),
        ("feed.feature-ready", "22:23:52.554  [feed] feature ready: 1920x1080 DLAA, flags=74 (SDR MVLowRes DepthInverted AutoExposure), color R8G8B8A8_UNORM -> output R8G8B8A8_UNORM", "017"),
        ("feed.fault-stack", "09:17:18.642  [feed] evaluate fault stack, by module (innermost first): D3D12Core.dll <- nvngx_dlssnr.dll <- _nvngx.dll <- renodx-dlss5.addon64 <- dlss5-feed.addon64 <- dxgi.dll", "030"),
        ("feed.crash-recorded", "22:23:52.655  ### CRASH RECORDED ###  exception 0xE06D7363 at 00007FFAFF25187A in C:\\WINDOWS\\System32\\KERNELBASE.dll; this add-on was last doing: running the D3D12 evaluate", "017"),
        ("feed.crash-dump", "20:50:45.656  [feed32] crash dump written: F:\\Gry\\Need For Speed III (Modern Bundle)\\dlss5-feed-crash.dmp -- attach it to the issue with this log", "101"),
        ("feed.evaluate-raised", "09:17:18.642  [feed] evaluate raised 0xC0000005 (reading address FFFFFFFFFFFFFFFF) (caught; nothing submitted)", "030"),
        ("feed.create-feature-raised", "10:00:00.000  [feed] CreateFeature raised exception 0xC0000005 -- the DLSS 5 add-on crashed building the feature", "chain.py:2030"),
        ("feed.init-result", "10:00:00.000  [feed] SuperSampling.FeatureInitResult: 0xBAD00005 (NVSDK_NGX_Result_FAIL_FeatureNotSupported)", "chain.py:2174"),
        ("feed.not-in-process", "10:00:00.000  [feed] NGX would not set DLSS up inside this game's process (0xBAD00005)", "chain.py:2179"),
        ("feed.stands-down", "10:00:00.000  [feed] dlss5-feed-helper.addon64 is beside it: dlss5-feed.addon64 stands down", "chain.py:2151"),
        ("feed.stopped", "22:23:52.628  stopped: the DLSS evaluate crashed (the DLSS 5 add-on may be incompatible with this game/resolution). The game renders normally. See dlss5-feed.log for the detail.", "017"),
        ("feed.old-compiler", "10:00:00.000  [feed] the game's d3dcompiler_47.dll rejects cs_5_1", "chain.py:2042"),
        ("feed.frame-pacer", "00:56:26.703  [feed] an external frame pacer is presenting this swapchain: 7623 presents against 6098 frames fed since the first fed frame (1.25x).", "063"),
        ("feed.ngx-available", "10:00:00.000  [feed] SuperSampling.Available=0", "chain.py:2049"),
        ("feed.ngx-initialised", "10:00:00.000  [feed] NVSDK_NGX_D3D12_Init_with_ProjectID -> 0x00000001", "chain.py:2047"),
        ("feed.resource-build-failed", "10:00:00.000  [feed] failure: resource build (CreateCommittedResource 0x80070057)", "chain.py:2304"),
        ("feed.invalid-redist", "10:00:00.000  [feed] D3D12CreateDevice failed with error code 0x887E0003", "chain.py:717"),
        ("host.banner", "01:20:34.700  dlss5-feed-host64 1.19.0 (built Oct 11 2026 07:49:34) started", "helper.py:36"),
        ("host.said", "01:20:34.848  [host] DLSS 5 add-on file: renodx-dlss5.addon64", "482"),
        ("host.device-removed", "16:56:00.000  [host] Present failed 0x887A0005 (device removed)", "helper.py:39"),
        ("host.consumer-outcome", "16:56:00.000  [host] neural consumer outcome: did not intercept feature 18", "helper.py:40"),
        ("host.neural-uplift", "01:20:34.860  [host] NeuralUplift was unset; wrote NeuralUplift=1 into the host's ReShade.ini (neural rendering on)", "482"),
        ("host.ngx-init", "01:20:52.842  [host] NVSDK_NGX_D3D12_Init -> 0x00000001 (Success)", "482"),
        ("host.addon-file", "01:20:34.848  [host] DLSS 5 add-on file: renodx-dlss5.addon64", "482"),
        ("host.addon-version", "01:20:34.854  [host] DLSS 5 add-on: v0.2026.923.307 (file version 0.2026.923.307) -- v4.7+ (lazy adoption, colour bridge, workset pool) engine", "482"),
        ("host.got-runtime", "16:55:26.484  [host] feature ready: 2560x1440 DLAA flags=74", "511"),
        ("host.frame-delivered", "16:55:26.502  [host] frame 1 evaluated (0 presents skipped so far, 0 owed)", "511"),
        ("host.feature-ready", "16:55:26.484  [host] feature ready: 2560x1440 DLAA flags=74", "511"),
        ("host.fault-stack", "08:23:38.519  [host] evaluate fault stack, by module (innermost first): D3D12Core.dll <- nvngx_dlssnr.dll <- _nvngx.dll <- renodx-dlss5.addon64 <- dlss5-feed-host64.exe <- KERNEL32.DLL <- ntdll.dll", "917"),
        ("host.ngx-initialised", "01:20:52.842  [host] NVSDK_NGX_D3D12_Init -> 0x00000001 (Success)", "482"),
        ("bridge.attached", "13:20:09.511  dlss5-bridge 1.4.12 (built Sep  5 2026 16:37:23) attached.", "1014"),
        ("bridge.frame", "13:21:00.000  [bridge] frame 1 delivered (2560x1440)", "model.py:126"),
        ("bridge.mirror-frame", "13:21:00.000  [vkmirror] frame 1 recorded (2560x1440)", "model.py:128"),
        ("bridge.feature-ready", "13:21:00.000  [bridge] feature ready: 2560x1440 DLAA", "model.py:135"),
        ("bridge.evaluate-calls", "13:37:43.124    CreateFeature calls: 1, EvaluateFeature calls: 1800", "model.py:135"),
        ("bridge.no-calls", "13:37:43.124    CreateFeature calls: 0, EvaluateFeature calls: 0", "1014"),
        ("bridge.create-failed", "13:21:00.000  [bridge] CreateFeature failed with result 0xBAD00005, NVSDK_NGX_Result_FAIL_FeatureNotSupported", "model.py:139"),
        ("bridge.evaluate-failed", "13:21:00.000  [bridge] evaluate failed with result 0xBAD00001, NVSDK_NGX_Result_FAIL_Denied", "model.py:167"),
        ("bridge.rate", "13:21:10.000  [bridge] 600 frames: bridge CPU 0,41 ms/frame | frame interval 16,67 ms (60,0 fps)  WINDOW NOT IN FOCUS", "model.py:143"),
        ("bridge.stopped", "13:22:00.000  [bridge] stopped: evaluate. The game renders normally.", "model.py:151"),
        ("bridge.evaluate-raised", "13:22:00.000  [bridge] evaluate raised exception 0xC0000005 -- disabling", "model.py:152"),
        ("bridge.synth-raised", "13:22:00.000  [synth] the D3D12 evaluate raised exception 0xC0000005 after 1200 delivered frames", "model.py:153"),
        ("bridge.flow-stopped", "13:22:00.000  [synth] optical flow: the driver's optical flow engine has stopped", "model.py:157"),
        ("bridge.mirror-refused", "13:22:00.000  [vkmirror] the game's swap chain is not one the mirror can import. The game's own DLSS was forwarded", "model.py:163"),
        ("bridge.faulted-in", "13:22:00.000  [bridge]   it faulted in C:\\Windows\\System32\\D3D12Core.dll", "model.py:172"),
        ("bridge.crash-recorded", "13:22:00.000  ### CRASH RECORDED ###", "model.py:175"),
        ("bridge.exception", "13:22:00.000    exception 0xC0000005 (access violation)", "model.py:177"),
        ("bridge.crash-in", "13:22:00.000    in: C:\\Windows\\System32\\D3D12Core.dll", "model.py:178"),
        ("bridge.on-d3d12", "13:51:15.870  [vkmirror] ReShade created an effect runtime on D3D12. The mirror leaves it: only a Vulkan runtime can carry the import, and one may still arrive.", "1014"),
    ];

    // (kind, the look-alike it must not read, where it comes from)
    private static readonly (string Kind, string Line, string Source)[] _decoys =
    [
        ("reshade.started", "18:11:40:500 [19340] | INFO  | Running crosire's ReShade overlay", "spelled"),
        ("reshade.addon-registered", "19:36:28:600 [44720] | INFO  | Unregistered add-on \"DLSS 5 Feed 0.13.1-beta.1\".", "spelled"),
        ("reshade.proxy-loaded", "09:00:00:000 [ 100] | INFO  | Initializing crosire's ReShade version '6.4.1' (64-bit) loaded from 'C:\\Games\\X\\dxgi.dll' into 'C:\\Games\\X\\x.exe' ...", "spelled: not a d3d9.dll"),
        ("reshade.d3d9-device", "09:12:40:239 [15468] | INFO  | Redirecting IDirect3D9::CreateDevice(this = 00000000) ...", "spelled"),
        ("reshade.create-swapchain", "09:00:01:000 [ 100] | INFO  | Redirecting vkCreateSwapchainKHR(device = 0000020A) ...", "spelled: the Vulkan call is its own kind"),
        ("reshade.presenting", "09:00:01:000 [ 100] | INFO  | the game kept presenting", "spelled"),
        ("reshade.vulkan-swapchain", "09:00:01:000 [ 100] | INFO  | Redirecting vkDestroySwapchainKHR(device = 0000020A) ...", "spelled"),
        ("reshade.exiting", "19:36:28:681 [44720] | INFO  | Exited with code 0.", "spelled"),
        ("reshade.shader-failed", "14:08:04:115 [ 5288] | WARN  | Successfully compiled 'D:\\SteamLibrary\\steamapps\\common\\R.U.S.E\\reshade-shaders\\Shaders\\lumenite_Kernel.fx' in 7.445000 s with warnings:", "024"),
        ("reshade.hook-failed", "13:20:14:652 [  992] | DEBUG | [DLSS 5 Neural Rendering] vtable::Hook(NVSDK_NGX_D3D12_EvaluateFeaturehooked (0x00007ffad8674470 ) (0x00007ffb10f8d8a8))", "1014"),
        ("reshade.hooked", "22:23:50:819 [16676] | ERROR | [DLSS 5 Neural Rendering] vtable::Hook(Failed to find NVSDK_NGX_D3D12_EvaluateFeature_C)", "017"),
        ("reshade.untested-build", "18:11:41:338 [19340] | WARN  | [DLSS 5 Neural Rendering] DLSS5 Generic: signed runtime (tested build)", "spelled"),
        ("reshade.desktop-focus", "09:00:01:000 [ 100] | INFO  | The focus window is the game's window.", "spelled"),
        ("reshade.voice", "18:11:41:655 [19340] | INFO  | Redirecting IDXGIFactory::CreateSwapChain(this = 0000013AEA1B66A0, pDevice = 0000013AE832FF70) ...", "013: ReShade's own line names no add-on"),
        ("reshade.got-going", "18:11:40:500 [19340] | INFO  | Initializing crosire's ReShade version '6.4.1' (64-bit)", "spelled: ReShade only started"),
        ("reshade.stamped", "22:23:52.628  stopped: the DLSS evaluate crashed", "017's feed log: the feed's clock, not ReShade's"),
        ("reshade.shutdown", "19:36:28:600 [44720] | INFO  | Loading add-on from 'C:\\Games\\X\\dlss5-feed.addon64' ...", "spelled"),
        ("reshade.nrpre", "21:27:04:257 [23104] | INFO  | [DLSS5 NR Pre-Upscale] settings loaded", "spelled: no [NRPRE] tag"),
        ("reshade.nrpre-settings", "21:27:04:257 [23104] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] settings saved: enabled=1", "spelled"),
        ("reshade.nrpre-hook", "21:27:04:714 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] hook on NVSDK_NGX_D3D12_CreateFeature: OK (module 0)", "390"),
        ("reshade.nrpre-create", "21:27:05:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] CreateFeature id=1 -> res=0x1", "spelled: not the neural feature"),
        ("reshade.nrpre-snippet", "21:27:05:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] 2a: direct route", "spelled"),
        ("reshade.nrpre-heartbeat", "21:27:10:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] HB interval 5 s", "spelled"),
        ("reshade.nrpre-tick", "21:27:10:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] DIAG tick=600 frames=598", "spelled"),
        ("reshade.nrpre-evaluation", "21:27:10:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] eval feat=18 skipped (no output)", "spelled"),
        ("reshade.nrpre-reset", "21:27:20:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] resetting state (device destroyed)", "routes.py:1093: the reset on the way out"),
        ("reshade.uplift", "10:00:00:000 [ 100] | INFO  | neural uplift switched on", "spelled"),
        ("reshade.uplift-registered", "10:00:00:000 [ 100] | INFO  | [Uplift] Uplift 1.2.0 unregistered", "spelled"),
        ("reshade.uplift-other-nr", "10:00:00:000 [ 100] | INFO  | [Uplift] OptiScaler is loaded", "spelled"),
        ("reshade.uplift-game-ngx", "10:00:00:000 [ 100] | INFO  | [Uplift] NVIDIA's DLSS loaded nvngx_dlss.dll from the game's folder", "spelled"),
        ("reshade.uplift-runtime-missing", "10:00:00:000 [ 100] | INFO  | [Uplift] nvngx_dlssnr.dll found next to the add-on", "spelled"),
        ("reshade.uplift-helper-failed", "10:00:00:000 [ 100] | INFO  | [Uplift] Uplift's 64-bit helper started", "spelled"),
        ("reshade.uplift-could-not-start", "10:00:00:000 [ 100] | INFO  | [Uplift] Uplift started on this GPU", "spelled"),
        ("reshade.uplift-ran", "10:00:00:000 [ 100] | INFO  | [Uplift] NR skipped the game's frame (no depth)", "spelled"),
        ("reshade.uplift-switch", "10:00:00:000 [ 100] | INFO  | [Uplift] Enabled read as 1 from ReShade.ini", "spelled"),
        ("reshade.stopped", "22:23:45:000 [16676] | WARN  | [DLSS 5 Feed 0.13.1-beta.1] [DLSS 5 Feed] DLSS5_Feed.fx is not loaded (technique/textures missing)", "017"),
        ("feed.attached", "02:30:05.199  dlss5-feed32 1.16.0-beta.5 commit 89942bf (built Sep 19 2026 09:07:47) attached AGAIN in the same process (ReShade loaded the add-on a second time; the log above is the earlier attach).", "348"),
        ("feed.addon", "01:20:34.848  [host] DLSS 5 add-on file: renodx-dlss5.addon64", "482's helper log"),
        ("feed.technique", "08:23:31.157  [feed32] effects: technique found, DLSS5_MV found, DLSS5_Depth found", "917: the 32-bit spelling is technique-found"),
        ("feed.technique-found", "18:11:41.966  [feed] effects: DLSS5_Feed.fx technique MISSING, ColorInput MISSING", "013"),
        ("feed.not-loaded", "19:12:51.814  [feed] effects: DLSS5_Feed.fx technique found, ColorInput found", "045"),
        ("feed.unresolved", "18:29:21.331  [feed] DLSS5_Feed.fx resolved after 10 s", "spelled"),
        ("feed.mv-provider", "18:11:41.966  [feed] config: DLSS5_MV_PROVIDER=3 (LumeniteFX Kernel)", "spelled: no technique named"),
        ("feed.mv-probe", "09:17:18.495  [feed] MV     3840x1080 R16G16_FLOAT via D3D12->D3D11", "030"),
        ("feed.depth-probe", "22:23:52.429  [feed] Depth  1920x1080 R32_FLOAT via D3D12->D3D11", "017"),
        ("feed.host-spawned", "01:20:30.071  [feed32] starting the 64-bit host in the background (the game keeps rendering)", "482"),
        ("feed.host-connected", "19:18:05.661  [feed32] the host had not connected yet; stopping it without the save grace", "987"),
        ("feed.protocol-mismatch", "08:23:37.232  [feed32] host connected in 6062 ms (protocol v11, Vulkan client)", "917"),
        ("feed.late-registration", "19:18:06.745  [feed32] ReShade accepted the add-on registration", "spelled"),
        ("feed.host-lost", "11:18:38.625  [feed32] host lost: frame message failed (exit code 3765269347)", "156"),
        ("feed.present-probe-zero", "04:42:30.430  [feed] present probe: 116 presents / 116 frames fed since the last rebase (1.00x)", "spelled"),
        ("feed.kept-presenting", "04:42:39.941  [feed] the game stopped presenting", "spelled"),
        ("feed.building", "00:51:02.971  [feed32] the host answered the build in 844 ms", "480"),
        ("feed.got-runtime", "01:21:19.013  [feed] vkCreateDevice hook removed", "482"),
        ("feed.frame-delivered", "00:11:34.888  [feed] STALL frame 1: interval 63.4 ms | feed 66.02 ms (of which NGX evaluate 64.68 ms)", "037"),
        ("feed.first-frame-fed", "15:35:17.286  [feed] frame fed from thread 20956, not the usual 2796 -- Present is off-thread", "616"),
        ("feed.feed-rate", "21:59:57.431  [feed] 600 frames: feed GPU 0.83 ms/frame", "spelled"),
        ("feed.feature-ready", "00:56:00.504  [feed] overlay: rebuilding the feature to apply a creation-time setting", "063"),
        ("feed.fault-stack", "09:17:18.642  [feed] no stack by module could be read", "spelled"),
        ("feed.crash-recorded", "22:23:52.656  [feed] crash dump FAILED (D:\\WWZtest5\\World.War.Z.Undead.Sea-CODEX\\World.War.Z.Undead.Sea-CODEX\\World War Z Undead Sea\\en_us\\client\\bin\\pc\\dlss5-feed-crash.dmp, error 2147943398)", "017"),
        ("feed.crash-dump", "22:23:52.656  [feed] crash dump FAILED (D:\\WWZtest5\\World.War.Z.Undead.Sea-CODEX\\World.War.Z.Undead.Sea-CODEX\\World War Z Undead Sea\\en_us\\client\\bin\\pc\\dlss5-feed-crash.dmp, error 2147943398)", "017"),
        ("feed.evaluate-raised", "09:17:18.643  [feed] evaluate raised exception 0xC0000005 (caught; nothing was submitted)", "030: the reference reads only the spelling without 'exception'"),
        ("feed.create-feature-raised", "10:00:00.000  [feed] CreateFeature returned 0x00000001", "spelled"),
        ("feed.init-result", "10:00:00.000  [feed] SuperSampling.FeatureInitResult: pending", "spelled"),
        ("feed.not-in-process", "10:00:00.000  [feed] NGX would set DLSS up inside this game's process", "spelled"),
        ("feed.stands-down", "10:00:00.000  [feed] dlss5-feed-helper.addon64 stands down", "spelled: the other add-on"),
        ("feed.stopped", "19:18:05.661  [feed32] the host had not connected yet; stopping it without the save grace", "987"),
        ("feed.old-compiler", "10:00:00.000  [feed] d3dcompiler_47.dll compiles cs_5_0", "spelled"),
        ("feed.frame-pacer", "02:30:03.413  [feed] vkQueuePresentKHR hook installed (59F49760): counting presents against frames fed, to detect an external frame pacer (Smooth Motion is invisible to a module check on Vulkan)", "348"),
        ("feed.ngx-available", "10:00:00.000  [feed] SuperSampling.NeedsUpdatedDriver=0", "spelled"),
        ("feed.ngx-initialised", "10:00:00.000  [feed] NVSDK_NGX_D3D12_Init -> 0xBAD00005", "spelled: a refusal"),
        ("feed.resource-build-failed", "10:00:00.000  [feed] failure: command list", "spelled"),
        ("feed.invalid-redist", "10:00:00.000  [feed] D3D12CreateDevice failed with error code 0x887A0004", "spelled: another code"),
        ("host.banner", "01:20:34.848  [host] DLSS 5 add-on file: renodx-dlss5.addon64", "482"),
        ("host.said", "01:20:34.700  dlss5-feed-host64 1.19.0 (built Oct 11 2026 07:49:34) started", "helper.py:36: the banner"),
        ("host.device-removed", "16:56:00.000  [host] Present failed 0x887A0006 (device hung)", "spelled"),
        ("host.consumer-outcome", "16:56:00.000  [host] neural consumer ready", "spelled"),
        ("host.neural-uplift", "16:55:22.962  [host] NeuralUplift unset", "spelled"),
        ("host.ngx-init", "01:20:52.842  [host] NVSDK_NGX_D3D12_Init -> 0xBAD00005 (FAIL_FeatureNotSupported)", "spelled"),
        ("host.addon-file", "01:20:34.854  [host] DLSS 5 add-on: v0.2026.923.307 (file version 0.2026.923.307)", "482"),
        ("host.addon-version", "01:20:34.848  [host] DLSS 5 add-on file: renodx-dlss5.addon64", "482"),
        ("host.got-runtime", "01:20:34.848  [host] DLSS 5 add-on file: renodx-dlss5.addon64", "482"),
        ("bridge.attached", "13:20:09.511  dlss5-bridge 1.4.12 (built Sep  5 2026 16:37:23) detached.", "spelled"),
        ("bridge.frame", "13:21:00.000  [bridge] frame 1 dropped", "spelled"),
        ("bridge.mirror-frame", "13:21:00.000  [vkmirror] frame 1 delivered", "spelled"),
        ("bridge.feature-ready", "13:21:00.000  [synth] feature ready", "spelled: not the bridge's own"),
        ("bridge.evaluate-calls", "13:37:43.124    CreateFeature calls: 0, EvaluateFeature calls: 0", "1014"),
        ("bridge.no-calls", "13:37:43.124    CreateFeature calls: 1, EvaluateFeature calls: 0", "spelled"),
        ("bridge.create-failed", "13:37:43.124    CreateFeature calls: 0, EvaluateFeature calls: 0", "1014"),
        ("bridge.evaluate-failed", "13:21:00.000  [bridge] evaluate failed 3 times", "spelled"),
        ("bridge.rate", "13:21:00.000  [bridge] 600 frames delivered so far.", "model.py:126: the running count"),
        ("bridge.stopped", "21:44:25.120  shut down cleanly.", "862"),
        ("bridge.evaluate-raised", "13:22:00.000  [bridge] evaluate raised exception 0xC0000005 (caught)", "spelled"),
        ("bridge.synth-raised", "13:22:00.000  [synth] the D3D12 evaluate raised exception 0xC0000005", "spelled"),
        ("bridge.flow-stopped", "13:22:00.000  [synth] optical flow: the driver's optical flow engine has started", "spelled"),
        ("bridge.mirror-refused", "21:44:18.472  [vkmirror] ReShade created an effect runtime on Vulkan. The mirror takes it.", "862"),
        ("bridge.faulted-in", "13:22:00.000  [bridge] it did not fault", "spelled"),
        ("bridge.crash-recorded", "13:22:00.000  The previous run crashed:", "live.py:226"),
        ("bridge.exception", "13:22:00.000    exception 0x5", "spelled: not a code"),
        ("bridge.crash-in", "13:22:00.000    within: the session", "spelled"),
        ("bridge.on-d3d12", "21:44:18.472  [vkmirror] ReShade created an effect runtime on Vulkan. The mirror takes it.", "862"),
    ];

    public static IEnumerable<object[]> Golden => _golden.Select(row => new object[] { row.Kind, row.Line, row.Source });

    public static IEnumerable<object[]> Decoys => _decoys.Select(row => new object[] { row.Kind, row.Line, row.Source });

    [TestMethod]
    [DynamicData(nameof(Golden))]
    public void A_golden_line_is_read_as_its_kind(string kind, string line, string source) =>
        Assert.IsTrue(KindsOf(line).Contains(kind), $"{kind} did not read its golden line ({source})");

    [TestMethod]
    [DynamicData(nameof(Decoys))]
    public void A_look_alike_is_not_read_as_the_kind(string kind, string line, string source) =>
        Assert.IsFalse(KindsOf(line).Contains(kind), $"{kind} read its look-alike ({source})");

    [TestMethod]
    public void Every_kind_of_these_readers_has_a_golden_line_and_a_look_alike_but_the_decisive_ones_the_feed_covers()
    {
        string[] decisive = [.. DecisiveLines.For("x").Select(DecisiveLines.Local)];
        string[] owed = [.. LineKinds.All.Where(kind => _readers.Contains(kind.Reader) && (kind.Reader == FeedLog.Reader || !decisive.Contains(DecisiveLines.Local(kind)))).Select(kind => kind.Name)];

        Assert.IsEmpty(owed.Except(_golden.Select(row => row.Kind)), "no golden line: " + string.Join(", ", owed.Except(_golden.Select(row => row.Kind))));
        Assert.IsEmpty(owed.Except(_decoys.Select(row => row.Kind)), "no look-alike: " + string.Join(", ", owed.Except(_decoys.Select(row => row.Kind))));
    }

    [TestMethod]
    public void The_helper_and_ReShade_read_the_decisive_lines_with_the_feeds_patterns()
    {
        foreach (string reader in (string[])[HostLog.Reader, ReshadeLog.Reader])
        {
            LineKind[] theirs = [.. LineKinds.All.Where(kind => kind.Reader == reader)];
            foreach (LineKind feed in DecisiveLines.For(FeedLog.Reader))
            {
                LineKind same = theirs.Single(kind => DecisiveLines.Local(kind) == DecisiveLines.Local(feed));
                Assert.AreSame(feed.Pattern, same.Pattern, same.Name);
            }
        }
    }

    // The kinds of every reader the line is read as, the reader known by its stamp being irrelevant: each kind's pattern alone decides.
    private static HashSet<string> KindsOf(string line) => [.. LogLines.Of(line, LineKinds.All).Select(read => read.Kind.Name)];
}
