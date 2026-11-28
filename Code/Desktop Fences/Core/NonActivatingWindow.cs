using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Desktop_Fences;

public class NonActivatingWindow : Window
{
    private const int WM_SYSCOMMAND = 0x0112;
    private const int SC_MAXIMIZE = 0xF030;
    private const int SC_RESTORE = 0xF120;

    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATE = 3;
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private bool _focusPreventionEnabled = true;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwndSource = (HwndSource)PresentationSource.FromVisual(this);
        hwndSource.AddHook(WndProc);
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        long exStyle = GetWindowLongPtrSafe(hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtrSafe(hwnd, GWL_EXSTYLE, new IntPtr(exStyle | (uint)WS_EX_NOACTIVATE));
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {

        const int WM_ENTERSIZEMOVE = 0x0231; // Resizing starts
        const int WM_EXITSIZEMOVE = 0x0232;  // Resizing ends
        const int WM_SIZING = 0x0214;        // Stepped resizing

        if (msg == WM_SIZING)
        {
            SnapSizingRect(hwnd, unchecked((int)wParam.ToInt64()), lParam);
            handled = true;
            return new IntPtr(1);
        }

        if (msg == WM_ENTERSIZEMOVE)
        {
            FenceManager.OnResizingStarted(this);
        }
        else if (msg == WM_EXITSIZEMOVE)
        {
            FenceManager.OnResizingEnded(this);
        }

        // Handle existing focus prevention

        if (_focusPreventionEnabled && msg == WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(MA_NOACTIVATE);
        }

        // Block Aero Snap maximize/restore commands
        if (msg == WM_SYSCOMMAND)
        {
            int command = unchecked((int)wParam.ToInt64()) & 0xFFF0;
            if (command == SC_MAXIMIZE || command == SC_RESTORE)
            {
                handled = true;
                return IntPtr.Zero;
            }
        }

        return IntPtr.Zero;
    }

    public void EnableFocusPrevention(bool enable)
    {
        _focusPreventionEnabled = enable;
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        long exStyle = GetWindowLongPtrSafe(hwnd, GWL_EXSTYLE).ToInt64();
        if (enable)
        {
            SetWindowLongPtrSafe(hwnd, GWL_EXSTYLE, new IntPtr(exStyle | (uint)WS_EX_NOACTIVATE));
        }
        else
        {
            SetWindowLongPtrSafe(hwnd, GWL_EXSTYLE, new IntPtr(exStyle & ~((long)(uint)WS_EX_NOACTIVATE)));
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WIN32_RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private void SnapSizingRect(IntPtr hwnd, int edge, IntPtr lParam)
    {
        var rect = Marshal.PtrToStructure<WIN32_RECT>(lParam);
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
        int stepX = Math.Max(1, (int)Math.Round(20 * dpi.DpiScaleX));
        int stepY = Math.Max(1, (int)Math.Round(20 * dpi.DpiScaleY));
        int minW = Math.Max(stepX * 5, (int)Math.Round(120 * dpi.DpiScaleX));
        int minH = Math.Max(stepY * 4, (int)Math.Round(80 * dpi.DpiScaleY));

        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;

        int snappedW = Math.Max(minW, (int)Math.Round((double)width / stepX) * stepX);
        int snappedH = Math.Max(minH, (int)Math.Round((double)height / stepY) * stepY);

        // WMSZ_LEFT=1, WMSZ_RIGHT=2, WMSZ_TOP=3, WMSZ_TOPLEFT=4, WMSZ_TOPRIGHT=5, WMSZ_BOTTOM=6, WMSZ_BOTTOMLEFT=7, WMSZ_BOTTOMRIGHT=8
        if (edge == 1 || edge == 4 || edge == 7)
            rect.Left = rect.Right - snappedW;
        else if (edge == 2 || edge == 5 || edge == 8)
            rect.Right = rect.Left + snappedW;

        if (edge == 3 || edge == 4 || edge == 5)
            rect.Top = rect.Bottom - snappedH;
        else if (edge == 6 || edge == 7 || edge == 8)
            rect.Bottom = rect.Top + snappedH;

        Marshal.StructureToPtr(rect, lParam, false);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern IntPtr GetWindowLongPtr32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    private static IntPtr GetWindowLongPtrSafe(IntPtr hWnd, int nIndex) =>
        IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : GetWindowLongPtr32(hWnd, nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern IntPtr SetWindowLongPtr32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    private static IntPtr SetWindowLongPtrSafe(IntPtr hWnd, int nIndex, IntPtr dwNewLong) =>
        IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong) : SetWindowLongPtr32(hWnd, nIndex, dwNewLong);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private const int SW_SHOWNOACTIVATE = 4;

    public void ShowWithoutActivation()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        ShowWindow(hwnd, SW_SHOWNOACTIVATE);
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    public void BeginKeyboardInteractiveEdit(UIElement targetElement)
    {
        EnableFocusPrevention(false);

        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        IntPtr foregroundHwnd = GetForegroundWindow();

        if (foregroundHwnd != hwnd && foregroundHwnd != IntPtr.Zero)
        {
            uint foregroundThread = GetWindowThreadProcessId(foregroundHwnd, out _);
            uint currentThread = GetCurrentThreadId();

            if (foregroundThread != currentThread)
            {
                AttachThreadInput(currentThread, foregroundThread, true);
                SetForegroundWindow(hwnd);
                AttachThreadInput(currentThread, foregroundThread, false);
            }
            else
            {
                SetForegroundWindow(hwnd);
            }
        }
        else
        {
            SetForegroundWindow(hwnd);
        }

        // Deferred focus to ensure the OS has actually switched foreground windows
        this.Dispatcher.BeginInvoke(new Action(() =>
        {
            targetElement.Focus();
            if (targetElement is System.Windows.Controls.TextBox tb) tb.SelectAll();
            else if (targetElement is System.Windows.Controls.ComboBox cb)
            {
                var innerTextBox = (System.Windows.Controls.TextBox)cb.Template.FindName("PART_EditableTextBox", cb);
                innerTextBox?.Focus();
                innerTextBox?.SelectAll();
            }
        }), System.Windows.Threading.DispatcherPriority.Input);
    }

    public void EndKeyboardInteractiveEdit()
    {
        EnableFocusPrevention(true);
        System.Windows.Input.Keyboard.ClearFocus();
    }

}