using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace CDS.ScriptChat.Core;

/// <summary>
/// The user's login keychain, through the Security framework (D29).
/// </summary>
/// <remarks>
/// This is the file-based keychain. The newer "data protection" one refuses an app that is not
/// signed with an entitlement, which would rule out every app run from a build folder.
/// </remarks>
[SupportedOSPlatform("macos")]
internal sealed partial class NativeKeychain : IKeychain
{
    private const string SecurityPath = "/System/Library/Frameworks/Security.framework/Security";
    private const string CoreFoundationPath = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    /// <inheritdoc />
    public int Add(string service, string account, string label, byte[] secret)
    {
        using var serviceString = CreateString(service);
        using var accountString = CreateString(account);
        using var labelString = CreateString(label);

        // Mutable, so that this copy can be cleared once Keychain has taken its own.
        using var data = Check(CFDataCreateMutable(0, secret.Length));
        CFDataAppendBytes(data, secret, secret.Length);
        try
        {
            using var item = CreateDictionary(
            [
                .. Identify(serviceString, accountString),
                (Constants.AttrLabel, labelString.DangerousGetHandle()),
                (Constants.ValueData, data.DangerousGetHandle()),
            ]);

            return SecItemAdd(item, 0);
        }
        finally
        {
            Clear(CFDataGetMutableBytePtr(data), secret.Length);
        }
    }

    /// <inheritdoc />
    public int Read(string service, string account, out byte[] secret)
    {
        secret = [];

        using var serviceString = CreateString(service);
        using var accountString = CreateString(account);
        using var query = CreateDictionary(
        [
            .. Identify(serviceString, accountString),
            (Constants.ReturnData, Constants.True),
        ]);

        var status = SecItemCopyMatching(query, out var data);
        using (data)
        {
            if (status != KeychainStatus.Success || data.IsInvalid)
            {
                return status;
            }

            // A copy made for this call alone, so clearing it does not touch the stored item.
            var length = checked((int)CFDataGetLength(data));
            var bytes = CFDataGetBytePtr(data);
            secret = GC.AllocateUninitializedArray<byte>(length, pinned: true);
            if (length > 0)
            {
                Marshal.Copy(bytes, secret, 0, length);
                Clear(bytes, length);
            }

            return status;
        }
    }

    /// <inheritdoc />
    public int Delete(string service, string account)
    {
        using var serviceString = CreateString(service);
        using var accountString = CreateString(account);
        using var query = CreateDictionary(Identify(serviceString, accountString));

        return SecItemDelete(query);
    }

    private static (nint Key, nint Value)[] Identify(CoreFoundationHandle service, CoreFoundationHandle account) =>
    [
        (Constants.Class, Constants.ClassGenericPassword),
        (Constants.AttrService, service.DangerousGetHandle()),
        (Constants.AttrAccount, account.DangerousGetHandle()),

        // Never copied to the user's other devices through iCloud.
        (Constants.AttrSynchronizable, Constants.False),
    ];

    private static CoreFoundationHandle CreateString(string value) =>
        Check(CFStringCreateWithCharacters(0, value, value.Length));

    /// <summary>The dictionary keeps what it is given alive, so the caller may release its own handles in any order.</summary>
    private static CoreFoundationHandle CreateDictionary((nint Key, nint Value)[] entries) =>
        Check(CFDictionaryCreate(
            0,
            [.. entries.Select(entry => entry.Key)],
            [.. entries.Select(entry => entry.Value)],
            entries.Length,
            Constants.DictionaryKeyCallBacks,
            Constants.DictionaryValueCallBacks));

    private static CoreFoundationHandle Check(CoreFoundationHandle handle) =>
        handle.IsInvalid ? throw new IOException("The Keychain request could not be created.") : handle;

    private static unsafe void Clear(nint bytes, int length)
    {
        if (bytes != 0)
        {
            CryptographicOperations.ZeroMemory(new Span<byte>((void*)bytes, length));
        }
    }

    [LibraryImport(SecurityPath)]
    private static partial int SecItemAdd(CoreFoundationHandle attributes, nint result);

    [LibraryImport(SecurityPath)]
    private static partial int SecItemCopyMatching(CoreFoundationHandle query, out CoreFoundationHandle result);

    [LibraryImport(SecurityPath)]
    private static partial int SecItemDelete(CoreFoundationHandle query);

    [LibraryImport(CoreFoundationPath, StringMarshalling = StringMarshalling.Utf16)]
    private static partial CoreFoundationHandle CFStringCreateWithCharacters(nint allocator, string characters, nint length);

    [LibraryImport(CoreFoundationPath)]
    private static partial CoreFoundationHandle CFDataCreateMutable(nint allocator, nint capacity);

    [LibraryImport(CoreFoundationPath)]
    private static partial void CFDataAppendBytes(CoreFoundationHandle data, ReadOnlySpan<byte> bytes, nint length);

    [LibraryImport(CoreFoundationPath)]
    private static partial nint CFDataGetMutableBytePtr(CoreFoundationHandle data);

    [LibraryImport(CoreFoundationPath)]
    private static partial nint CFDataGetBytePtr(CoreFoundationHandle data);

    [LibraryImport(CoreFoundationPath)]
    private static partial nint CFDataGetLength(CoreFoundationHandle data);

    [LibraryImport(CoreFoundationPath)]
    private static partial CoreFoundationHandle CFDictionaryCreate(
        nint allocator,
        nint[] keys,
        nint[] values,
        nint count,
        nint keyCallBacks,
        nint valueCallBacks);

    [LibraryImport(CoreFoundationPath)]
    private static partial void CFRelease(nint reference);

    /// <summary>An object this class created or was given to own, released when disposed.</summary>
    private sealed class CoreFoundationHandle() : SafeHandle(0, ownsHandle: true)
    {
        public override bool IsInvalid => handle == 0;

        protected override bool ReleaseHandle()
        {
            CFRelease(handle);
            return true;
        }
    }

    /// <summary>The frameworks' exported constants. They live as long as the process, so are never released.</summary>
    private static class Constants
    {
        private static readonly nint s_security = NativeLibrary.Load(SecurityPath);
        private static readonly nint s_coreFoundation = NativeLibrary.Load(CoreFoundationPath);

        public static readonly nint Class = Value(s_security, "kSecClass");
        public static readonly nint ClassGenericPassword = Value(s_security, "kSecClassGenericPassword");
        public static readonly nint AttrService = Value(s_security, "kSecAttrService");
        public static readonly nint AttrAccount = Value(s_security, "kSecAttrAccount");
        public static readonly nint AttrLabel = Value(s_security, "kSecAttrLabel");
        public static readonly nint AttrSynchronizable = Value(s_security, "kSecAttrSynchronizable");
        public static readonly nint ValueData = Value(s_security, "kSecValueData");
        public static readonly nint ReturnData = Value(s_security, "kSecReturnData");
        public static readonly nint True = Value(s_coreFoundation, "kCFBooleanTrue");
        public static readonly nint False = Value(s_coreFoundation, "kCFBooleanFalse");
        public static readonly nint DictionaryKeyCallBacks = NativeLibrary.GetExport(s_coreFoundation, "kCFTypeDictionaryKeyCallBacks");
        public static readonly nint DictionaryValueCallBacks = NativeLibrary.GetExport(s_coreFoundation, "kCFTypeDictionaryValueCallBacks");

        private static nint Value(nint library, string name) => Marshal.ReadIntPtr(NativeLibrary.GetExport(library, name));
    }
}
