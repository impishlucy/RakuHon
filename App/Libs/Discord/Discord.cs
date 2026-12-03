// Discord Social SDK — C ABI bindings for .NET MAUI (rich presence + account linking).
// Requires <AllowUnsafeBlocks>true</AllowUnsafeBlocks>.
using System.Runtime.InteropServices;
using System.Text;
#if IOS || MACCATALYST
using AOT = ObjCRuntime;
#endif

namespace Discord.Sdk;

public enum ActivityTypes { Playing = 0, Streaming = 1, Listening = 2, Watching = 3, CustomStatus = 4, Competing = 5, HangStatus = 6 }
public enum AuthorizationTokenType { User = 0, Bearer = 1 }
public enum LoggingSeverity { Verbose = 1, Info = 2, Warning = 3, Error = 4, None = 5 }

public static unsafe class NativeMethods
{
#if IOS || MACCATALYST
    const string LibraryName = "__Internal";
#else
    const string LibraryName = "discord_partner_sdk";
#endif

    static NativeMethods() => Discord_ResetCallbacks();

    [StructLayout(LayoutKind.Sequential)] public struct Discord_String { public byte* ptr; public UIntPtr size; }
    [StructLayout(LayoutKind.Sequential)] public struct ClientNative { public IntPtr Handle; }
    [StructLayout(LayoutKind.Sequential)] public struct ClientResultNative { public IntPtr Handle; }
    [StructLayout(LayoutKind.Sequential)] public struct ActivityNative { public IntPtr Handle; }
    [StructLayout(LayoutKind.Sequential)] public struct ActivityAssetsNative { public IntPtr Handle; }
    [StructLayout(LayoutKind.Sequential)] public struct ActivityTimestampsNative { public IntPtr Handle; }
    [StructLayout(LayoutKind.Sequential)] public struct AuthorizationArgsNative { public IntPtr Handle; }
    [StructLayout(LayoutKind.Sequential)] public struct AuthorizationCodeVerifierNative { public IntPtr Handle; }
    [StructLayout(LayoutKind.Sequential)] public struct AuthorizationCodeChallengeNative { public IntPtr Handle; }

    // ---------- strings ----------
    public static Discord_String ToNative(string? value)
    {
        if (value is null) return default;
        return new Discord_String
        {
            ptr = (byte*)Marshal.StringToCoTaskMemUTF8(value),
            size = (UIntPtr)Encoding.UTF8.GetByteCount(value)
        };
    }

    public static void FreeNative(Discord_String s)
    {
        if (s.ptr != null) Marshal.FreeCoTaskMem((IntPtr)s.ptr);
    }

    public static string ReadAndFree(Discord_String s)
    {
        if (s.ptr == null) return string.Empty;
        var text = Marshal.PtrToStringUTF8((IntPtr)s.ptr, (int)s.size);
        Discord_Free(s.ptr);
        return text;
    }

    // ---------- callback userdata (roots BOTH delegates) ----------
    internal sealed class ManagedUserData
    {
        readonly Delegate _managed;
        readonly Delegate _native;

        ManagedUserData(Delegate managed, Delegate native)
        {
            _managed = managed;
            _native = native;
        }

        static readonly Discord_FreeFn FreeDelegate = UnmanagedFree;
        public static readonly void* Free = (void*)Marshal.GetFunctionPointerForDelegate(FreeDelegate);

        [AOT.MonoPInvokeCallback(typeof(Discord_FreeFn))]
        static void UnmanagedFree(void* ptr)
        {
            var handle = GCHandle.FromIntPtr((IntPtr)ptr);
            if (handle.Target is ManagedUserData data)
                GC.KeepAlive(data._native);   // keep the native thunk alive until native is done
            handle.Free();
        }

        public static void* Create(Delegate managed, Delegate native)
            => GCHandle.ToIntPtr(GCHandle.Alloc(new ManagedUserData(managed, native))).ToPointer();

        public static T Get<T>(void* ptr) where T : Delegate
            => (T)((ManagedUserData)GCHandle.FromIntPtr((IntPtr)ptr).Target!)._managed;
    }

    // ---------- unmanaged callback signatures + trampolines ----------
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void Discord_FreeFn(void* ptr);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void OnStatusChanged(Client.Status status, Client.Error error, int errorDetail, void* userData);
    [AOT.MonoPInvokeCallback(typeof(OnStatusChanged))]
    public static void OnStatusChanged_Handler(Client.Status status, Client.Error error, int errorDetail, void* userData)
    {
        try { ManagedUserData.Get<Client.OnStatusChanged>(userData)(status, error, errorDetail); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void LogCallback(Discord_String message, LoggingSeverity severity, void* userData);
    [AOT.MonoPInvokeCallback(typeof(LogCallback))]
    public static void LogCallback_Handler(Discord_String message, LoggingSeverity severity, void* userData)
    {
        try { ManagedUserData.Get<Client.LogCallback>(userData)(ReadAndFree(message), severity); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void TokenExpirationCallback(void* userData);
    [AOT.MonoPInvokeCallback(typeof(TokenExpirationCallback))]
    public static void TokenExpirationCallback_Handler(void* userData)
    {
        try { ManagedUserData.Get<Client.TokenExpirationCallback>(userData)(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void AuthorizationCallback(ClientResultNative* result, Discord_String code, Discord_String redirectUri, void* userData);
    [AOT.MonoPInvokeCallback(typeof(AuthorizationCallback))]
    public static void AuthorizationCallback_Handler(ClientResultNative* result, Discord_String code, Discord_String redirectUri, void* userData)
    {
        try
        {
            ManagedUserData.Get<Client.AuthorizationCallback>(userData)(
                new ClientResult(result), ReadAndFree(code), ReadAndFree(redirectUri));
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void TokenExchangeCallback(ClientResultNative* result, Discord_String accessToken, Discord_String refreshToken,
        AuthorizationTokenType tokenType, int expiresIn, Discord_String scopes, void* userData);
    [AOT.MonoPInvokeCallback(typeof(TokenExchangeCallback))]
    public static void TokenExchangeCallback_Handler(ClientResultNative* result, Discord_String accessToken, Discord_String refreshToken,
        AuthorizationTokenType tokenType, int expiresIn, Discord_String scopes, void* userData)
    {
        try
        {
            ManagedUserData.Get<Client.TokenExchangeCallback>(userData)(
                new ClientResult(result), ReadAndFree(accessToken), ReadAndFree(refreshToken), tokenType, expiresIn, ReadAndFree(scopes));
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void UpdateTokenCallback(ClientResultNative* result, void* userData);
    [AOT.MonoPInvokeCallback(typeof(UpdateTokenCallback))]
    public static void UpdateTokenCallback_Handler(ClientResultNative* result, void* userData)
    {
        try { ManagedUserData.Get<Client.UpdateTokenCallback>(userData)(new ClientResult(result)); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void UpdateRichPresenceCallback(ClientResultNative* result, void* userData);
    [AOT.MonoPInvokeCallback(typeof(UpdateRichPresenceCallback))]
    public static void UpdateRichPresenceCallback_Handler(ClientResultNative* result, void* userData)
    {
        try { ManagedUserData.Get<Client.UpdateRichPresenceCallback>(userData)(new ClientResult(result)); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    // ---------- C ABI ----------
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_RunCallbacks();
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_ResetCallbacks();
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Free(void* ptr);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_ClientResult_Drop(ClientResultNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool Discord_ClientResult_Successful(ClientResultNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_ClientResult_Error(ClientResultNative* self, Discord_String* returnValue);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Activity_Init(ActivityNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Activity_Drop(ActivityNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Activity_SetType(ActivityNative* self, ActivityTypes value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Activity_SetDetails(ActivityNative* self, Discord_String* value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Activity_SetState(ActivityNative* self, Discord_String* value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Activity_SetAssets(ActivityNative* self, ActivityAssetsNative* value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Activity_SetTimestamps(ActivityNative* self, ActivityTimestampsNative* value);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_ActivityAssets_Init(ActivityAssetsNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_ActivityAssets_Drop(ActivityAssetsNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_ActivityAssets_SetLargeImage(ActivityAssetsNative* self, Discord_String* value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_ActivityAssets_SetLargeText(ActivityAssetsNative* self, Discord_String* value);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_ActivityTimestamps_Init(ActivityTimestampsNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_ActivityTimestamps_Drop(ActivityTimestampsNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_ActivityTimestamps_SetStart(ActivityTimestampsNative* self, ulong value);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_AuthorizationArgs_Init(AuthorizationArgsNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_AuthorizationArgs_Drop(AuthorizationArgsNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_AuthorizationArgs_SetClientId(AuthorizationArgsNative* self, ulong value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_AuthorizationArgs_SetScopes(AuthorizationArgsNative* self, Discord_String value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_AuthorizationArgs_SetCodeChallenge(AuthorizationArgsNative* self, AuthorizationCodeChallengeNative* value);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_AuthorizationCodeVerifier_Drop(AuthorizationCodeVerifierNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_AuthorizationCodeVerifier_Challenge(AuthorizationCodeVerifierNative* self, AuthorizationCodeChallengeNative* returnValue);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_AuthorizationCodeVerifier_Verifier(AuthorizationCodeVerifierNative* self, Discord_String* returnValue);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_AuthorizationCodeChallenge_Drop(AuthorizationCodeChallengeNative* self);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_Init(ClientNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_Drop(ClientNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_SetApplicationId(ClientNative* self, ulong applicationId);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_Connect(ClientNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_Disconnect(ClientNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern Client.Status Discord_Client_GetStatus(ClientNative* self);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_GetDefaultPresenceScopes(Discord_String* returnValue);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_SetStatusChangedCallback(ClientNative* self, OnStatusChanged cb, void* free, void* userData);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_AddLogCallback(ClientNative* self, LogCallback cb, void* free, void* userData, LoggingSeverity minSeverity);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_SetTokenExpirationCallback(ClientNative* self, TokenExpirationCallback cb, void* free, void* userData);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_CreateAuthorizationCodeVerifier(ClientNative* self, AuthorizationCodeVerifierNative* returnValue);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_Authorize(ClientNative* self, AuthorizationArgsNative* args, AuthorizationCallback cb, void* free, void* userData);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_GetToken(ClientNative* self, ulong applicationId, Discord_String code, Discord_String codeVerifier, Discord_String redirectUri, TokenExchangeCallback cb, void* free, void* userData);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_RefreshToken(ClientNative* self, ulong applicationId, Discord_String refreshToken, TokenExchangeCallback cb, void* free, void* userData);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_UpdateToken(ClientNative* self, AuthorizationTokenType tokenType, Discord_String token, UpdateTokenCallback cb, void* free, void* userData);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_UpdateRichPresence(ClientNative* self, ActivityNative* activity, UpdateRichPresenceCallback cb, void* free, void* userData);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] public static extern void Discord_Client_ClearRichPresence(ClientNative* self);
}

public sealed unsafe class ClientResult : IDisposable
{
    internal NativeMethods.ClientResultNative Self;
    int _disposed;

    internal ClientResult(NativeMethods.ClientResultNative* ptr) => Self = *ptr;
    ~ClientResult() => Dispose();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        GC.SuppressFinalize(this);
        fixed (NativeMethods.ClientResultNative* p = &Self) NativeMethods.Discord_ClientResult_Drop(p);
    }

    public bool Successful()
    {
        fixed (NativeMethods.ClientResultNative* p = &Self) return NativeMethods.Discord_ClientResult_Successful(p);
    }

    public string Error()
    {
        var s = new NativeMethods.Discord_String();
        fixed (NativeMethods.ClientResultNative* p = &Self) NativeMethods.Discord_ClientResult_Error(p, &s);
        return NativeMethods.ReadAndFree(s);
    }
}

public sealed unsafe class ActivityAssets : IDisposable
{
    internal NativeMethods.ActivityAssetsNative Self;
    int _disposed;

    public ActivityAssets()
    {
        fixed (NativeMethods.ActivityAssetsNative* p = &Self) NativeMethods.Discord_ActivityAssets_Init(p);
    }
    ~ActivityAssets() => Dispose();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        GC.SuppressFinalize(this);
        fixed (NativeMethods.ActivityAssetsNative* p = &Self) NativeMethods.Discord_ActivityAssets_Drop(p);
    }

    public void SetLargeImage(string? value)
    {
        var s = NativeMethods.ToNative(value);
        fixed (NativeMethods.ActivityAssetsNative* p = &Self)
            NativeMethods.Discord_ActivityAssets_SetLargeImage(p, value is null ? null : &s);
        NativeMethods.FreeNative(s);
    }

    public void SetLargeText(string? value)
    {
        var s = NativeMethods.ToNative(value);
        fixed (NativeMethods.ActivityAssetsNative* p = &Self)
            NativeMethods.Discord_ActivityAssets_SetLargeText(p, value is null ? null : &s);
        NativeMethods.FreeNative(s);
    }
}

public sealed unsafe class ActivityTimestamps : IDisposable
{
    internal NativeMethods.ActivityTimestampsNative Self;
    int _disposed;

    public ActivityTimestamps()
    {
        fixed (NativeMethods.ActivityTimestampsNative* p = &Self) NativeMethods.Discord_ActivityTimestamps_Init(p);
    }
    ~ActivityTimestamps() => Dispose();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        GC.SuppressFinalize(this);
        fixed (NativeMethods.ActivityTimestampsNative* p = &Self) NativeMethods.Discord_ActivityTimestamps_Drop(p);
    }

    public void SetStart(ulong value)
    {
        fixed (NativeMethods.ActivityTimestampsNative* p = &Self) NativeMethods.Discord_ActivityTimestamps_SetStart(p, value);
    }
}

public sealed unsafe class Activity : IDisposable
{
    internal NativeMethods.ActivityNative Self;
    int _disposed;

    public Activity()
    {
        fixed (NativeMethods.ActivityNative* p = &Self) NativeMethods.Discord_Activity_Init(p);
    }
    ~Activity() => Dispose();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        GC.SuppressFinalize(this);
        fixed (NativeMethods.ActivityNative* p = &Self) NativeMethods.Discord_Activity_Drop(p);
    }

    public void SetType(ActivityTypes value)
    {
        fixed (NativeMethods.ActivityNative* p = &Self) NativeMethods.Discord_Activity_SetType(p, value);
    }

    public void SetDetails(string? value)
    {
        var s = NativeMethods.ToNative(value);
        fixed (NativeMethods.ActivityNative* p = &Self)
            NativeMethods.Discord_Activity_SetDetails(p, value is null ? null : &s);
        NativeMethods.FreeNative(s);
    }

    public void SetState(string? value)
    {
        var s = NativeMethods.ToNative(value);
        fixed (NativeMethods.ActivityNative* p = &Self)
            NativeMethods.Discord_Activity_SetState(p, value is null ? null : &s);
        NativeMethods.FreeNative(s);
    }

    public void SetAssets(ActivityAssets? value)
    {
        if (value is null)
        {
            fixed (NativeMethods.ActivityNative* p = &Self) NativeMethods.Discord_Activity_SetAssets(p, null);
            return;
        }
        fixed (NativeMethods.ActivityAssetsNative* v = &value.Self)
        fixed (NativeMethods.ActivityNative* p = &Self)
            NativeMethods.Discord_Activity_SetAssets(p, v);
    }

    public void SetTimestamps(ActivityTimestamps? value)
    {
        if (value is null)
        {
            fixed (NativeMethods.ActivityNative* p = &Self) NativeMethods.Discord_Activity_SetTimestamps(p, null);
            return;
        }
        fixed (NativeMethods.ActivityTimestampsNative* v = &value.Self)
        fixed (NativeMethods.ActivityNative* p = &Self)
            NativeMethods.Discord_Activity_SetTimestamps(p, v);
    }
}

public sealed unsafe class AuthorizationCodeChallenge : IDisposable
{
    internal NativeMethods.AuthorizationCodeChallengeNative Self;
    int _disposed;

    internal AuthorizationCodeChallenge(NativeMethods.AuthorizationCodeChallengeNative native) => Self = native;
    ~AuthorizationCodeChallenge() => Dispose();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        GC.SuppressFinalize(this);
        fixed (NativeMethods.AuthorizationCodeChallengeNative* p = &Self) NativeMethods.Discord_AuthorizationCodeChallenge_Drop(p);
    }
}

public sealed unsafe class AuthorizationCodeVerifier : IDisposable
{
    internal NativeMethods.AuthorizationCodeVerifierNative Self;
    int _disposed;

    internal AuthorizationCodeVerifier(NativeMethods.AuthorizationCodeVerifierNative native) => Self = native;
    ~AuthorizationCodeVerifier() => Dispose();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        GC.SuppressFinalize(this);
        fixed (NativeMethods.AuthorizationCodeVerifierNative* p = &Self) NativeMethods.Discord_AuthorizationCodeVerifier_Drop(p);
    }

    public AuthorizationCodeChallenge Challenge()
    {
        var native = new NativeMethods.AuthorizationCodeChallengeNative();
        fixed (NativeMethods.AuthorizationCodeVerifierNative* p = &Self)
            NativeMethods.Discord_AuthorizationCodeVerifier_Challenge(p, &native);
        return new AuthorizationCodeChallenge(native);
    }

    public string Verifier()
    {
        var s = new NativeMethods.Discord_String();
        fixed (NativeMethods.AuthorizationCodeVerifierNative* p = &Self)
            NativeMethods.Discord_AuthorizationCodeVerifier_Verifier(p, &s);
        return NativeMethods.ReadAndFree(s);
    }
}

public sealed unsafe class AuthorizationArgs : IDisposable
{
    internal NativeMethods.AuthorizationArgsNative Self;
    int _disposed;

    public AuthorizationArgs()
    {
        fixed (NativeMethods.AuthorizationArgsNative* p = &Self) NativeMethods.Discord_AuthorizationArgs_Init(p);
    }
    ~AuthorizationArgs() => Dispose();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        GC.SuppressFinalize(this);
        fixed (NativeMethods.AuthorizationArgsNative* p = &Self) NativeMethods.Discord_AuthorizationArgs_Drop(p);
    }

    public void SetClientId(ulong value)
    {
        fixed (NativeMethods.AuthorizationArgsNative* p = &Self) NativeMethods.Discord_AuthorizationArgs_SetClientId(p, value);
    }

    public void SetScopes(string value)
    {
        var s = NativeMethods.ToNative(value);
        fixed (NativeMethods.AuthorizationArgsNative* p = &Self) NativeMethods.Discord_AuthorizationArgs_SetScopes(p, s);
        NativeMethods.FreeNative(s);
    }

    public void SetCodeChallenge(AuthorizationCodeChallenge? value)
    {
        if (value is null)
        {
            fixed (NativeMethods.AuthorizationArgsNative* p = &Self)
                NativeMethods.Discord_AuthorizationArgs_SetCodeChallenge(p, null);
            return;
        }
        fixed (NativeMethods.AuthorizationCodeChallengeNative* v = &value.Self)
        fixed (NativeMethods.AuthorizationArgsNative* p = &Self)
            NativeMethods.Discord_AuthorizationArgs_SetCodeChallenge(p, v);
    }
}

public sealed unsafe class Client : IDisposable
{
    public enum Status { Disconnected = 0, Connecting = 1, Connected = 2, Ready = 3, Reconnecting = 4, Disconnecting = 5, HttpWait = 6 }
    public enum Error { None = 0, ConnectionFailed = 1, UnexpectedClose = 2, ConnectionCanceled = 3 }

    public delegate void OnStatusChanged(Status status, Error error, int errorDetail);
    public delegate void LogCallback(string message, LoggingSeverity severity);
    public delegate void TokenExpirationCallback();
    public delegate void AuthorizationCallback(ClientResult result, string code, string redirectUri);
    public delegate void TokenExchangeCallback(ClientResult result, string accessToken, string refreshToken, AuthorizationTokenType tokenType, int expiresIn, string scopes);
    public delegate void UpdateTokenCallback(ClientResult result);
    public delegate void UpdateRichPresenceCallback(ClientResult result);

    internal NativeMethods.ClientNative Self;
    int _disposed;

    public Client()
    {
        fixed (NativeMethods.ClientNative* p = &Self) NativeMethods.Discord_Client_Init(p);
    }
    ~Client() => Dispose();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        GC.SuppressFinalize(this);
        fixed (NativeMethods.ClientNative* p = &Self) NativeMethods.Discord_Client_Drop(p);
    }

    public static string GetDefaultPresenceScopes()
    {
        var s = new NativeMethods.Discord_String();
        NativeMethods.Discord_Client_GetDefaultPresenceScopes(&s);
        return NativeMethods.ReadAndFree(s);
    }

    public void SetApplicationId(ulong applicationId)
    {
        fixed (NativeMethods.ClientNative* p = &Self) NativeMethods.Discord_Client_SetApplicationId(p, applicationId);
    }

    public void Connect()
    {
        fixed (NativeMethods.ClientNative* p = &Self) NativeMethods.Discord_Client_Connect(p);
    }

    public void Disconnect()
    {
        fixed (NativeMethods.ClientNative* p = &Self) NativeMethods.Discord_Client_Disconnect(p);
    }

    public Status GetStatus()
    {
        fixed (NativeMethods.ClientNative* p = &Self) return NativeMethods.Discord_Client_GetStatus(p);
    }

    public void SetStatusChangedCallback(OnStatusChanged callback)
    {
        NativeMethods.OnStatusChanged native = NativeMethods.OnStatusChanged_Handler;
        var userData = NativeMethods.ManagedUserData.Create(callback, native);
        fixed (NativeMethods.ClientNative* p = &Self)
            NativeMethods.Discord_Client_SetStatusChangedCallback(p, native, NativeMethods.ManagedUserData.Free, userData);
    }

    public void AddLogCallback(LogCallback callback, LoggingSeverity minSeverity)
    {
        NativeMethods.LogCallback native = NativeMethods.LogCallback_Handler;
        var userData = NativeMethods.ManagedUserData.Create(callback, native);
        fixed (NativeMethods.ClientNative* p = &Self)
            NativeMethods.Discord_Client_AddLogCallback(p, native, NativeMethods.ManagedUserData.Free, userData, minSeverity);
    }

    public void SetTokenExpirationCallback(TokenExpirationCallback callback)
    {
        NativeMethods.TokenExpirationCallback native = NativeMethods.TokenExpirationCallback_Handler;
        var userData = NativeMethods.ManagedUserData.Create(callback, native);
        fixed (NativeMethods.ClientNative* p = &Self)
            NativeMethods.Discord_Client_SetTokenExpirationCallback(p, native, NativeMethods.ManagedUserData.Free, userData);
    }

    public AuthorizationCodeVerifier CreateAuthorizationCodeVerifier()
    {
        var native = new NativeMethods.AuthorizationCodeVerifierNative();
        fixed (NativeMethods.ClientNative* p = &Self)
            NativeMethods.Discord_Client_CreateAuthorizationCodeVerifier(p, &native);
        return new AuthorizationCodeVerifier(native);
    }

    public void Authorize(AuthorizationArgs args, AuthorizationCallback callback)
    {
        NativeMethods.AuthorizationCallback native = NativeMethods.AuthorizationCallback_Handler;
        var userData = NativeMethods.ManagedUserData.Create(callback, native);
        fixed (NativeMethods.AuthorizationArgsNative* a = &args.Self)
        fixed (NativeMethods.ClientNative* p = &Self)
            NativeMethods.Discord_Client_Authorize(p, a, native, NativeMethods.ManagedUserData.Free, userData);
    }

    public void GetToken(ulong applicationId, string code, string codeVerifier, string redirectUri, TokenExchangeCallback callback)
    {
        var c = NativeMethods.ToNative(code);
        var v = NativeMethods.ToNative(codeVerifier);
        var r = NativeMethods.ToNative(redirectUri);
        NativeMethods.TokenExchangeCallback native = NativeMethods.TokenExchangeCallback_Handler;
        var userData = NativeMethods.ManagedUserData.Create(callback, native);
        fixed (NativeMethods.ClientNative* p = &Self)
            NativeMethods.Discord_Client_GetToken(p, applicationId, c, v, r, native, NativeMethods.ManagedUserData.Free, userData);
        NativeMethods.FreeNative(c);
        NativeMethods.FreeNative(v);
        NativeMethods.FreeNative(r);
    }

    public void RefreshToken(ulong applicationId, string refreshToken, TokenExchangeCallback callback)
    {
        var t = NativeMethods.ToNative(refreshToken);
        NativeMethods.TokenExchangeCallback native = NativeMethods.TokenExchangeCallback_Handler;
        var userData = NativeMethods.ManagedUserData.Create(callback, native);
        fixed (NativeMethods.ClientNative* p = &Self)
            NativeMethods.Discord_Client_RefreshToken(p, applicationId, t, native, NativeMethods.ManagedUserData.Free, userData);
        NativeMethods.FreeNative(t);
    }

    public void UpdateToken(AuthorizationTokenType tokenType, string token, UpdateTokenCallback callback)
    {
        var t = NativeMethods.ToNative(token);
        NativeMethods.UpdateTokenCallback native = NativeMethods.UpdateTokenCallback_Handler;
        var userData = NativeMethods.ManagedUserData.Create(callback, native);
        fixed (NativeMethods.ClientNative* p = &Self)
            NativeMethods.Discord_Client_UpdateToken(p, tokenType, t, native, NativeMethods.ManagedUserData.Free, userData);
        NativeMethods.FreeNative(t);
    }

    public void UpdateRichPresence(Activity activity, UpdateRichPresenceCallback callback)
    {
        NativeMethods.UpdateRichPresenceCallback native = NativeMethods.UpdateRichPresenceCallback_Handler;
        var userData = NativeMethods.ManagedUserData.Create(callback, native);
        fixed (NativeMethods.ActivityNative* a = &activity.Self)
        fixed (NativeMethods.ClientNative* p = &Self)
            NativeMethods.Discord_Client_UpdateRichPresence(p, a, native, NativeMethods.ManagedUserData.Free, userData);
    }

    public void ClearRichPresence()
    {
        fixed (NativeMethods.ClientNative* p = &Self) NativeMethods.Discord_Client_ClearRichPresence(p);
    }
}