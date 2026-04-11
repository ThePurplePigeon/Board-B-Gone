using System;
using System.Collections.Generic;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace SamplePlugin;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;

    private const string ScanCommandName = "/bbgscan";
    private const string NoticeAddonName = "_Notification";
    private const string WideTextAddonName = "_WideText";
    private const string StrategyBoardShareNeedle = "shared a strategy board";
    private const string StrategyBoardFallbackNeedle = "strategy board";

    private bool scannerEnabled;
    private bool autoCloseEnabled = true;
    private int notificationEventCount;
    private int wideTextEventCount;
    private Configuration configuration;

    public readonly WindowSystem WindowSystem = new("BoardBGone");

    public Plugin()
    {
        configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        autoCloseEnabled = configuration.AutoCloseEnabled;

        CommandManager.AddHandler(ScanCommandName, new CommandInfo(OnScanCommand)
        {
            HelpMessage = "Usage: /bbgscan on|off|status|check|autoclose on|autoclose off|autoclose status"
        });

        PluginInterface.UiBuilder.Draw += OnDrawUi;
        PluginInterface.UiBuilder.OpenMainUi += OnOpenMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += OnOpenConfigUi;

        EnableScanner();
        Log.Information($"[Board-B-Gone] Loaded. Auto-close={(autoCloseEnabled ? "ON" : "OFF")}");
    }

    public void Dispose()
    {
        DisableScanner();
        CommandManager.RemoveHandler(ScanCommandName);
        PluginInterface.UiBuilder.Draw -= OnDrawUi;
        PluginInterface.UiBuilder.OpenMainUi -= OnOpenMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= OnOpenConfigUi;
    }

    private void OnScanCommand(string command, string args)
    {
        var tokens = args.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0 || string.Equals(tokens[0], "status", StringComparison.OrdinalIgnoreCase))
        {
            ReportStatus();
            return;
        }

        if (string.Equals(tokens[0], "on", StringComparison.OrdinalIgnoreCase))
        {
            EnableScanner();
            return;
        }

        if (string.Equals(tokens[0], "off", StringComparison.OrdinalIgnoreCase))
        {
            DisableScanner();
            return;
        }

        if (string.Equals(tokens[0], "check", StringComparison.OrdinalIgnoreCase))
        {
            CheckNotificationAddonState();
            return;
        }

        if (string.Equals(tokens[0], "autoclose", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tokens[0], "auto-close", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tokens[0], "ac", StringComparison.OrdinalIgnoreCase))
        {
            var option = tokens.Length >= 2 ? tokens[1] : "status";
            if (string.Equals(option, "on", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "enable", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "true", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "1", StringComparison.OrdinalIgnoreCase))
            {
                autoCloseEnabled = true;
                ChatGui.Print("[Board-B-Gone] Auto-close enabled.");
                Log.Information("[Board-B-Gone] Auto-close changed to ON via command.");
                configuration.AutoCloseEnabled = true;
                configuration.Save();
                return;
            }

            if (string.Equals(option, "off", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "disable", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "false", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "0", StringComparison.OrdinalIgnoreCase))
            {
                autoCloseEnabled = false;
                ChatGui.Print("[Board-B-Gone] Auto-close disabled.");
                Log.Information("[Board-B-Gone] Auto-close changed to OFF via command.");
                configuration.AutoCloseEnabled = false;
                configuration.Save();
                RecoverNotificationAddonState();
                return;
            }

            ChatGui.Print($"[Board-B-Gone] Auto-close is {(autoCloseEnabled ? "ON" : "OFF")}.");
            return;
        }

        ChatGui.Print("[Board-B-Gone] Usage: /bbgscan on|off|status|check|autoclose on|autoclose off|autoclose status");
    }

    private void EnableScanner()
    {
        if (scannerEnabled)
        {
            ChatGui.Print("[Board-B-Gone] Scanner already enabled.");
            return;
        }

        scannerEnabled = true;
        notificationEventCount = 0;
        wideTextEventCount = 0;

        AddonLifecycle.RegisterListener(AddonEvent.PostRequestedUpdate, NoticeAddonName, OnNotificationAddonEvent);
        AddonLifecycle.RegisterListener(AddonEvent.PostRequestedUpdate, WideTextAddonName, OnWideTextAddonEvent);

        ChatGui.Print($"[Board-B-Gone] Scanner enabled. Auto-close is {(autoCloseEnabled ? "ON" : "OFF")}.");
        CheckNotificationAddonState();
    }

    private void DisableScanner()
    {
        if (!scannerEnabled)
        {
            return;
        }

        AddonLifecycle.UnregisterListener(AddonEvent.PostRequestedUpdate, NoticeAddonName, OnNotificationAddonEvent);
        AddonLifecycle.UnregisterListener(AddonEvent.PostRequestedUpdate, WideTextAddonName, OnWideTextAddonEvent);
        scannerEnabled = false;
        ChatGui.Print("[Board-B-Gone] Scanner disabled.");
    }

    private void OnNotificationAddonEvent(AddonEvent type, AddonArgs args)
    {
        if (args.Addon.IsNull)
        {
            return;
        }

        notificationEventCount++;
        Log.Information(
            $"[Board-B-Gone] [NoticeScan #{notificationEventCount}] {type} {args.AddonName} ready={args.Addon.IsReady} visible={args.Addon.IsVisible} values={args.Addon.AtkValuesCount} autoclose={(autoCloseEnabled ? "ON" : "OFF")}");
    }

    private void OnWideTextAddonEvent(AddonEvent type, AddonArgs args)
    {
        if (args.Addon.IsNull)
        {
            return;
        }

        wideTextEventCount++;

        var texts = ExtractTexts(args.Addon);
        var hasStrategySignal = ContainsStrategyBoardShareSignal(texts);
        var noticeVisible = IsNotificationVisible();
        Log.Information(
            $"[Board-B-Gone] [WideTextScan #{wideTextEventCount}] {type} {args.AddonName} extractedTexts={texts.Count} strategySignal={hasStrategySignal} noticeVisible={noticeVisible} autoclose={(autoCloseEnabled ? "ON" : "OFF")}");

        if (!hasStrategySignal)
        {
            return;
        }

        if (!autoCloseEnabled)
        {
            Log.Information("[Board-B-Gone] Auto-close OFF: strategy signal detected, skipping close.");
            return;
        }

        var closed = TryCloseAddonByName(NoticeAddonName);
        if (closed)
        {
            ChatGui.Print("[Board-B-Gone] Closed strategy-board notice.");
            Log.Information("[Board-B-Gone] Auto-closed strategy-board notice.");
        }
        else
        {
            Log.Information($"[Board-B-Gone] Strategy signal detected but close attempt did not find a visible {NoticeAddonName}.");
        }
    }

    private unsafe bool IsNotificationVisible()
    {
        var addon = GameGui.GetAddonByName<AtkUnitBase>(NoticeAddonName, 1);
        return addon != null && addon->IsReady && addon->IsVisible;
    }

    private static bool ContainsStrategyBoardShareSignal(IEnumerable<string> texts)
    {
        foreach (var text in texts)
        {
            var normalized = NormalizeForMatch(text);
            if (normalized.Contains(StrategyBoardShareNeedle, StringComparison.Ordinal))
            {
                return true;
            }

            if (normalized.Contains(StrategyBoardFallbackNeedle, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static unsafe List<string> ExtractTexts(Dalamud.Game.NativeWrapper.AtkUnitBasePtr addon)
    {
        var texts = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var value in addon.AtkValues)
        {
            object? parsed;
            try
            {
                parsed = value.GetValue();
            }
            catch
            {
                continue;
            }

            if (parsed is string s && !string.IsNullOrWhiteSpace(s))
            {
                var trimmed = s.Trim();
                if (seen.Add(trimmed))
                {
                    texts.Add(trimmed);
                }
            }
        }

        if (addon.Address == 0)
        {
            return texts;
        }

        var unitBase = (AtkUnitBase*)addon.Address;
        if (unitBase == null)
        {
            return texts;
        }

        var visitedManagers = new HashSet<nint>();
        CollectTextNodesFromManager(&unitBase->UldManager, seen, texts, visitedManagers);
        return texts;
    }

    private static unsafe void CollectTextNodesFromManager(
        AtkUldManager* manager,
        HashSet<string> seen,
        List<string> texts,
        HashSet<nint> visitedManagers)
    {
        if (manager == null || manager->NodeList == null)
        {
            return;
        }

        var key = (nint)manager;
        if (!visitedManagers.Add(key))
        {
            return;
        }

        for (var i = 0; i < manager->NodeListCount; i++)
        {
            var node = manager->NodeList[i];
            if (node == null)
            {
                continue;
            }

            if (node->Type == NodeType.Text)
            {
                var textNode = node->GetAsAtkTextNode();
                if (textNode == null)
                {
                    continue;
                }

                string? text;
                try
                {
                    text = textNode->NodeText.ToString();
                }
                catch
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                var trimmed = text.Trim();
                if (seen.Add(trimmed))
                {
                    texts.Add(trimmed);
                }
                continue;
            }

            if (node->Type == NodeType.Component)
            {
                var componentNode = node->GetAsAtkComponentNode();
                if (componentNode == null || componentNode->Component == null)
                {
                    continue;
                }

                CollectTextNodesFromManager(&componentNode->Component->UldManager, seen, texts, visitedManagers);
            }
        }
    }

    private static string NormalizeForMatch(string value)
    {
        var chars = value.ToLowerInvariant().ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (char.IsWhiteSpace(chars[i]))
            {
                chars[i] = ' ';
            }
        }

        return string.Join(" ", new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private unsafe bool TryCloseAddonByName(string addonName)
    {
        var addon = GameGui.GetAddonByName<AtkUnitBase>(addonName, 1);
        if (addon == null || !addon->IsReady || !addon->IsVisible)
        {
            return false;
        }

        // Fire close callback to let the game clear internal notice state/queues.
        var closed = addon->Close(fireCallback: true);
        if (!closed)
        {
            Log.Warning($"[Board-B-Gone] Failed to close addon '{addonName}' via callback-aware close.");
            return false;
        }

        return true;
    }

    private unsafe void RecoverNotificationAddonState()
    {
        var addon = GameGui.GetAddonByName<AtkUnitBase>(NoticeAddonName, 1);
        if (addon == null || !addon->IsReady)
        {
            return;
        }

        addon->SetAlpha(255);

        if (!addon->IsVisible)
        {
            if (addon->Open(addon->DepthLayer))
            {
                addon->Show(disableShowTransition: true, unsetShowHideFlags: 0);
                Log.Information("[Board-B-Gone] Recovered _Notification visibility after auto-close disable.");
            }
        }
    }

    private void ReportStatus()
    {
        ChatGui.Print($"[Board-B-Gone] Scanner {(scannerEnabled ? "enabled" : "disabled")}. Auto-close is {(autoCloseEnabled ? "ON" : "OFF")}.");
        CheckNotificationAddonState();
    }

    private void OnOpenMainUi()
    {
        ChatGui.Print("[Board-B-Gone] Main entrypoint: use /bbgscan status.");
    }

    private void OnOpenConfigUi()
    {
        ChatGui.Print("[Board-B-Gone] Config entrypoint: use /bbgscan autoclose on|off.");
    }

    private void OnDrawUi()
    {
        // Intentionally no custom window yet. Callback is registered for plugin validation.
    }

    private void CheckNotificationAddonState()
    {
        var addon = GameGui.GetAddonByName(NoticeAddonName, 1);
        if (addon.IsNull)
        {
            ChatGui.Print($"[Board-B-Gone] {NoticeAddonName} is not available.");
            return;
        }

        ChatGui.Print($"[Board-B-Gone] {NoticeAddonName}: ready={addon.IsReady}, visible={addon.IsVisible}, values={addon.AtkValuesCount}.");
    }
}
