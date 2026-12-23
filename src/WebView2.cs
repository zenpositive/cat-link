using System;
using System.Runtime.InteropServices;

namespace CatLink
{
    [StructLayout(LayoutKind.Sequential)] struct WvRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct WvColor { public byte A, R, G, B; }

    [ComImport, Guid("b96d755e-0319-4e92-a296-23436f46a1fc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2Environment
    {
        [PreserveSig] int CreateCoreWebView2Controller(IntPtr p0, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2CreateCoreWebView2ControllerCompletedHandler p1);
        [PreserveSig] int CreateWebResourceResponse(IntPtr p0, int p1, [MarshalAs(UnmanagedType.LPWStr)] string p2, [MarshalAs(UnmanagedType.LPWStr)] string p3, out IntPtr p4);
        [PreserveSig] int BrowserVersionString(out IntPtr p0);
        [PreserveSig] int add_NewBrowserVersionAvailable(IntPtr p0, out long p1);
        [PreserveSig] int remove_NewBrowserVersionAvailable(long p0);
    }

    [ComImport, Guid("c979903e-d4ca-4228-92eb-47ee3fa96eab"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2Controller2
    {
        [PreserveSig] int IsVisible(out int p0);
        [PreserveSig] int SetIsVisible(int p0);
        [PreserveSig] int Bounds(out WvRect p0);
        [PreserveSig] int SetBounds(WvRect p0);
        [PreserveSig] int ZoomFactor(out double p0);
        [PreserveSig] int SetZoomFactor(double p0);
        [PreserveSig] int add_ZoomFactorChanged(IntPtr p0, out long p1);
        [PreserveSig] int remove_ZoomFactorChanged(long p0);
        [PreserveSig] int SetBoundsAndZoomFactor(WvRect p0, double p1);
        [PreserveSig] int MoveFocus(int p0);
        [PreserveSig] int add_MoveFocusRequested(IntPtr p0, out long p1);
        [PreserveSig] int remove_MoveFocusRequested(long p0);
        [PreserveSig] int add_GotFocus(IntPtr p0, out long p1);
        [PreserveSig] int remove_GotFocus(long p0);
        [PreserveSig] int add_LostFocus(IntPtr p0, out long p1);
        [PreserveSig] int remove_LostFocus(long p0);
        [PreserveSig] int add_AcceleratorKeyPressed(IntPtr p0, out long p1);
        [PreserveSig] int remove_AcceleratorKeyPressed(long p0);
        [PreserveSig] int ParentWindow(out IntPtr p0);
        [PreserveSig] int SetParentWindow(IntPtr p0);
        [PreserveSig] int NotifyParentWindowPositionChanged();
        [PreserveSig] int Close();
        [PreserveSig] int CoreWebView2([MarshalAs(UnmanagedType.Interface)] out ICoreWebView2_4 p0);
        [PreserveSig] int DefaultBackgroundColor(out WvColor p0);
        [PreserveSig] int SetDefaultBackgroundColor(WvColor p0);
    }

    [ComImport, Guid("20d02d59-6df2-42dc-bd06-f98a694b1302"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2_4
    {
        [PreserveSig] int Settings([MarshalAs(UnmanagedType.Interface)] out ICoreWebView2Settings p0);
        [PreserveSig] int Source(out IntPtr p0);
        [PreserveSig] int Navigate([MarshalAs(UnmanagedType.LPWStr)] string p0);
        [PreserveSig] int NavigateToString([MarshalAs(UnmanagedType.LPWStr)] string p0);
        [PreserveSig] int add_NavigationStarting([MarshalAs(UnmanagedType.Interface)] ICoreWebView2NavigationStartingEventHandler p0, out long p1);
        [PreserveSig] int remove_NavigationStarting(long p0);
        [PreserveSig] int add_ContentLoading(IntPtr p0, out long p1);
        [PreserveSig] int remove_ContentLoading(long p0);
        [PreserveSig] int add_SourceChanged(IntPtr p0, out long p1);
        [PreserveSig] int remove_SourceChanged(long p0);
        [PreserveSig] int add_HistoryChanged(IntPtr p0, out long p1);
        [PreserveSig] int remove_HistoryChanged(long p0);
        [PreserveSig] int add_NavigationCompleted(IntPtr p0, out long p1);
        [PreserveSig] int remove_NavigationCompleted(long p0);
        [PreserveSig] int add_FrameNavigationStarting([MarshalAs(UnmanagedType.Interface)] ICoreWebView2NavigationStartingEventHandler p0, out long p1);
        [PreserveSig] int remove_FrameNavigationStarting(long p0);
        [PreserveSig] int add_FrameNavigationCompleted(IntPtr p0, out long p1);
        [PreserveSig] int remove_FrameNavigationCompleted(long p0);
        [PreserveSig] int add_ScriptDialogOpening(IntPtr p0, out long p1);
        [PreserveSig] int remove_ScriptDialogOpening(long p0);
        [PreserveSig] int add_PermissionRequested([MarshalAs(UnmanagedType.Interface)] ICoreWebView2PermissionRequestedEventHandler p0, out long p1);
        [PreserveSig] int remove_PermissionRequested(long p0);
        [PreserveSig] int add_ProcessFailed([MarshalAs(UnmanagedType.Interface)] ICoreWebView2ProcessFailedEventHandler p0, out long p1);
        [PreserveSig] int remove_ProcessFailed(long p0);
        [PreserveSig] int AddScriptToExecuteOnDocumentCreated([MarshalAs(UnmanagedType.LPWStr)] string p0, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2AddScriptToExecuteOnDocumentCreatedCompletedHandler p1);
        [PreserveSig] int RemoveScriptToExecuteOnDocumentCreated([MarshalAs(UnmanagedType.LPWStr)] string p0);
        [PreserveSig] int ExecuteScript([MarshalAs(UnmanagedType.LPWStr)] string p0, IntPtr p1);
        [PreserveSig] int CapturePreview(int p0, IntPtr p1, IntPtr p2);
        [PreserveSig] int Reload();
        [PreserveSig] int PostWebMessageAsJson([MarshalAs(UnmanagedType.LPWStr)] string p0);
        [PreserveSig] int PostWebMessageAsString([MarshalAs(UnmanagedType.LPWStr)] string p0);
        [PreserveSig] int add_WebMessageReceived(IntPtr p0, out long p1);
        [PreserveSig] int remove_WebMessageReceived(long p0);
        [PreserveSig] int CallDevToolsProtocolMethod([MarshalAs(UnmanagedType.LPWStr)] string p0, [MarshalAs(UnmanagedType.LPWStr)] string p1, IntPtr p2);
        [PreserveSig] int BrowserProcessId(out uint p0);
        [PreserveSig] int CanGoBack(out int p0);
        [PreserveSig] int CanGoForward(out int p0);
        [PreserveSig] int GoBack();
        [PreserveSig] int GoForward();
        [PreserveSig] int GetDevToolsProtocolEventReceiver([MarshalAs(UnmanagedType.LPWStr)] string p0, out IntPtr p1);
        [PreserveSig] int Stop();
        [PreserveSig] int add_NewWindowRequested([MarshalAs(UnmanagedType.Interface)] ICoreWebView2NewWindowRequestedEventHandler p0, out long p1);
        [PreserveSig] int remove_NewWindowRequested(long p0);
        [PreserveSig] int add_DocumentTitleChanged(IntPtr p0, out long p1);
        [PreserveSig] int remove_DocumentTitleChanged(long p0);
        [PreserveSig] int DocumentTitle(out IntPtr p0);
        [PreserveSig] int AddHostObjectToScript([MarshalAs(UnmanagedType.LPWStr)] string p0, IntPtr p1);
        [PreserveSig] int RemoveHostObjectFromScript([MarshalAs(UnmanagedType.LPWStr)] string p0);
        [PreserveSig] int OpenDevToolsWindow();
        [PreserveSig] int add_ContainsFullScreenElementChanged(IntPtr p0, out long p1);
        [PreserveSig] int remove_ContainsFullScreenElementChanged(long p0);
        [PreserveSig] int ContainsFullScreenElement(out int p0);
        [PreserveSig] int add_WebResourceRequested(IntPtr p0, out long p1);
        [PreserveSig] int remove_WebResourceRequested(long p0);
        [PreserveSig] int AddWebResourceRequestedFilter([MarshalAs(UnmanagedType.LPWStr)] string p0, int p1);
        [PreserveSig] int RemoveWebResourceRequestedFilter([MarshalAs(UnmanagedType.LPWStr)] string p0, int p1);
        [PreserveSig] int add_WindowCloseRequested(IntPtr p0, out long p1);
        [PreserveSig] int remove_WindowCloseRequested(long p0);
        [PreserveSig] int add_WebResourceResponseReceived(IntPtr p0, out long p1);
        [PreserveSig] int remove_WebResourceResponseReceived(long p0);
        [PreserveSig] int NavigateWithWebResourceRequest(IntPtr p0);
        [PreserveSig] int add_DOMContentLoaded(IntPtr p0, out long p1);
        [PreserveSig] int remove_DOMContentLoaded(long p0);
        [PreserveSig] int CookieManager(out IntPtr p0);
        [PreserveSig] int Environment([MarshalAs(UnmanagedType.Interface)] out ICoreWebView2Environment p0);
        [PreserveSig] int TrySuspend(IntPtr p0);
        [PreserveSig] int Resume();
        [PreserveSig] int IsSuspended(out int p0);
        [PreserveSig] int SetVirtualHostNameToFolderMapping([MarshalAs(UnmanagedType.LPWStr)] string p0, [MarshalAs(UnmanagedType.LPWStr)] string p1, int p2);
        [PreserveSig] int ClearVirtualHostNameToFolderMapping([MarshalAs(UnmanagedType.LPWStr)] string p0);
        [PreserveSig] int add_FrameCreated(IntPtr p0, out long p1);
        [PreserveSig] int remove_FrameCreated(long p0);
        [PreserveSig] int add_DownloadStarting([MarshalAs(UnmanagedType.Interface)] ICoreWebView2DownloadStartingEventHandler p0, out long p1);
        [PreserveSig] int remove_DownloadStarting(long p0);
    }

    [ComImport, Guid("e562e4f0-d7fa-43ac-8d71-c05150499f00"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2Settings
    {
        [PreserveSig] int IsScriptEnabled(out int p0);
        [PreserveSig] int SetIsScriptEnabled(int p0);
        [PreserveSig] int IsWebMessageEnabled(out int p0);
        [PreserveSig] int SetIsWebMessageEnabled(int p0);
        [PreserveSig] int AreDefaultScriptDialogsEnabled(out int p0);
        [PreserveSig] int SetAreDefaultScriptDialogsEnabled(int p0);
        [PreserveSig] int IsStatusBarEnabled(out int p0);
        [PreserveSig] int SetIsStatusBarEnabled(int p0);
        [PreserveSig] int AreDevToolsEnabled(out int p0);
        [PreserveSig] int SetAreDevToolsEnabled(int p0);
        [PreserveSig] int AreDefaultContextMenusEnabled(out int p0);
        [PreserveSig] int SetAreDefaultContextMenusEnabled(int p0);
        [PreserveSig] int AreHostObjectsAllowed(out int p0);
        [PreserveSig] int SetAreHostObjectsAllowed(int p0);
        [PreserveSig] int IsZoomControlEnabled(out int p0);
        [PreserveSig] int SetIsZoomControlEnabled(int p0);
        [PreserveSig] int IsBuiltInErrorPageEnabled(out int p0);
        [PreserveSig] int SetIsBuiltInErrorPageEnabled(int p0);
    }

    [ComImport, Guid("5b495469-e119-438a-9b18-7604f25f2e49"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2NavigationStartingEventArgs
    {
        [PreserveSig] int Uri(out IntPtr p0);
        [PreserveSig] int IsUserInitiated(out int p0);
        [PreserveSig] int IsRedirected(out int p0);
        [PreserveSig] int RequestHeaders(out IntPtr p0);
        [PreserveSig] int Cancel(out int p0);
        [PreserveSig] int SetCancel(int p0);
        [PreserveSig] int NavigationId(out ulong p0);
    }

    [ComImport, Guid("34acb11c-fc37-4418-9132-f9c21d1eafb9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2NewWindowRequestedEventArgs
    {
        [PreserveSig] int Uri(out IntPtr p0);
        [PreserveSig] int SetNewWindow([MarshalAs(UnmanagedType.Interface)] ICoreWebView2_4 p0);
        [PreserveSig] int NewWindow([MarshalAs(UnmanagedType.Interface)] out ICoreWebView2_4 p0);
        [PreserveSig] int SetHandled(int p0);
        [PreserveSig] int Handled(out int p0);
        [PreserveSig] int IsUserInitiated(out int p0);
        [PreserveSig] int GetDeferral(out IntPtr p0);
        [PreserveSig] int WindowFeatures(out IntPtr p0);
    }

    [ComImport, Guid("973ae2ef-ff18-4894-8fb2-3c758f046810"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2PermissionRequestedEventArgs
    {
        [PreserveSig] int Uri(out IntPtr p0);
        [PreserveSig] int PermissionKind(out int p0);
        [PreserveSig] int IsUserInitiated(out int p0);
        [PreserveSig] int State(out int p0);
        [PreserveSig] int SetState(int p0);
        [PreserveSig] int GetDeferral(out IntPtr p0);
    }

    [ComImport, Guid("e99bbe21-43e9-4544-a732-282764eafa60"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2DownloadStartingEventArgs
    {
        [PreserveSig] int DownloadOperation(out IntPtr p0);
        [PreserveSig] int Cancel(out int p0);
        [PreserveSig] int SetCancel(int p0);
        [PreserveSig] int ResultFilePath(out IntPtr p0);
        [PreserveSig] int SetResultFilePath([MarshalAs(UnmanagedType.LPWStr)] string p0);
        [PreserveSig] int Handled(out int p0);
        [PreserveSig] int SetHandled(int p0);
        [PreserveSig] int GetDeferral(out IntPtr p0);
    }

    [ComImport, Guid("8155a9a4-1474-4a86-8cae-151b0fa6b8ca"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2ProcessFailedEventArgs
    {
        [PreserveSig] int ProcessFailedKind(out int p0);
    }

    [ComImport, Guid("2fde08a8-1e9a-4766-8c05-95a9ceb9d1c5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2EnvironmentOptions
    {
        [PreserveSig] int AdditionalBrowserArguments(out IntPtr p0);
        [PreserveSig] int SetAdditionalBrowserArguments([MarshalAs(UnmanagedType.LPWStr)] string p0);
        [PreserveSig] int Language(out IntPtr p0);
        [PreserveSig] int SetLanguage([MarshalAs(UnmanagedType.LPWStr)] string p0);
        [PreserveSig] int TargetCompatibleBrowserVersion(out IntPtr p0);
        [PreserveSig] int SetTargetCompatibleBrowserVersion([MarshalAs(UnmanagedType.LPWStr)] string p0);
        [PreserveSig] int AllowSingleSignOnUsingOSPrimaryAccount(out int p0);
        [PreserveSig] int SetAllowSingleSignOnUsingOSPrimaryAccount(int p0);
    }

    [ComImport, Guid("4e8a3389-c9d8-4bd2-b6b5-124fee6cc14d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler
    {
        [PreserveSig] int Invoke(int p0, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2Environment p1);
    }

    [ComImport, Guid("6c4819f3-c9b7-4260-8127-c9f5bde7f68c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2CreateCoreWebView2ControllerCompletedHandler
    {
        [PreserveSig] int Invoke(int p0, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2Controller2 p1);
    }

    [ComImport, Guid("453e667f-12c7-49d4-be6d-ddbe7956f57a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2WebResourceRequestedEventArgs
    {
        [PreserveSig] int Request(out IntPtr p0);
        [PreserveSig] int Response(out IntPtr p0);
        [PreserveSig] int SetResponse(IntPtr p0);
    }

    [ComImport, Guid("ab00b74c-15f1-4646-80e8-e76341d25d71"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2WebResourceRequestedEventHandler
    {
        [PreserveSig] int Invoke(IntPtr p0, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2WebResourceRequestedEventArgs p1);
    }

    [ComImport, Guid("9adbe429-f36d-432b-9ddc-f8881fbd76e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2NavigationStartingEventHandler
    {
        [PreserveSig] int Invoke(IntPtr p0, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2NavigationStartingEventArgs p1);
    }

    [ComImport, Guid("d4c185fe-c81c-4989-97af-2d3fa7ab5651"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2NewWindowRequestedEventHandler
    {
        [PreserveSig] int Invoke(IntPtr p0, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2NewWindowRequestedEventArgs p1);
    }

    [ComImport, Guid("15e1c6a3-c72a-4df3-91d7-d097fbec6bfd"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2PermissionRequestedEventHandler
    {
        [PreserveSig] int Invoke(IntPtr p0, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2PermissionRequestedEventArgs p1);
    }

    [ComImport, Guid("efedc989-c396-41ca-83f7-07f845a55724"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2DownloadStartingEventHandler
    {
        [PreserveSig] int Invoke(IntPtr p0, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2DownloadStartingEventArgs p1);
    }

    [ComImport, Guid("79e0aea4-990b-42d9-aa1d-0fcc2e5bc7f1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2ProcessFailedEventHandler
    {
        [PreserveSig] int Invoke(IntPtr p0, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2ProcessFailedEventArgs p1);
    }


    [ComImport, Guid("b99369f3-9b11-47b5-bc6f-8e7895fcea17"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2AddScriptToExecuteOnDocumentCreatedCompletedHandler
    {
        [PreserveSig] int Invoke(int p0, [MarshalAs(UnmanagedType.LPWStr)] string p1);
    }

    [ComImport, Guid("0f99a40c-e962-4207-9e92-e3d542eff849"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2WebMessageReceivedEventArgs
    {
        [PreserveSig] int Source(out IntPtr p0);
        [PreserveSig] int WebMessageAsJson(out IntPtr p0);
        [PreserveSig] int TryGetWebMessageAsString(out IntPtr p0);
    }

    [ComImport, Guid("57213f19-00e6-49fa-8e07-898ea01ecbd2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2WebMessageReceivedEventHandler
    {
        [PreserveSig] int Invoke(IntPtr p0, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2WebMessageReceivedEventArgs p1);
    }

    [ComImport, Guid("38059770-9baa-11eb-a8b3-0242ac130003"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2FrameCreatedEventHandler
    {
        [PreserveSig] int Invoke(IntPtr p0, IntPtr p1);
    }
}
