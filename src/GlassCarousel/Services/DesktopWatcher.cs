using System;
using System.Collections.Generic;
using System.Text;
using GlassCarousel.Native;

namespace GlassCarousel.Services;

/// <summary>
/// Decide se "a área de trabalho está em primeiro plano" olhando a janela em foco.
/// É uma heurística por nome de classe de janela: Progman/WorkerW (área de trabalho),
/// barra de tarefas e bandeja contam como área de trabalho; qualquer outra janela, não.
/// </summary>
internal static class DesktopWatcher
{
    private static readonly HashSet<string> ShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "SHELLDLL_DefView",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "TopLevelWindowForOverflowXamlIsland"
    };

    /// <returns>true = área de trabalho (ou janela do próprio app); false = outro aplicativo; null = indeterminado.</returns>
    public static bool? IsDesktopForeground()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null; // transição de foco / tela bloqueada

        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == (uint)Environment.ProcessId) return true; // janelas do GlassCarousel (configurações, diálogos)

        var sb = new StringBuilder(256);
        if (NativeMethods.GetClassName(hwnd, sb, sb.Capacity) == 0) return null;
        return ShellClasses.Contains(sb.ToString());
    }
}
