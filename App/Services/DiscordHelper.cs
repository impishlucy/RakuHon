// AOT attribute shim for non-Apple targets.
// On iOS/MacCatalyst the bindings alias AOT -> ObjCRuntime instead.
#if !IOS && !MACCATALYST
namespace AOT
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MonoPInvokeCallbackAttribute : Attribute
    {
        public MonoPInvokeCallbackAttribute(Type delegateType) => DelegateType = delegateType;
        public Type DelegateType { get; }
    }
}
#endif

#if ANDROID
namespace RakuHon
{
    using Android.App;
    using Android.Content;
    using Java.Lang;

    public static class DiscordHelper
    {
        const string InitClass = "com.discord.socialsdk.DiscordSocialSdkInit";

        public static void InitAndroid(Activity activity)
        {
            var cls = Class.ForName(InitClass);
            var method = cls.GetDeclaredMethod("setEngineActivity", Class.ForName("android.app.Activity"));
            method.Invoke(null, activity);
        }

        public static void ForwardIntent(Intent? intent)
        {
            if (intent is null) return;
            var cls = Class.ForName(InitClass);
            foreach (var name in new[] { "onNewIntent", "handleIntent", "setEngineIntent" })
            {
                try
                {
                    cls.GetDeclaredMethod(name, Class.ForName("android.content.Intent")).Invoke(null, intent);
                    return;
                }
                catch (NoSuchMethodException) { }
            }
        }
    }
}
#endif