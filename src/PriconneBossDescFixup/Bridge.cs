using System.Reflection;
using HarmonyLib;

namespace PriconneBossDescFixup;

internal sealed class Bridge
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static readonly Type S = typeof(string), B = typeof(bool), I = typeof(int);
    readonly FieldInfo current, cache, whitespace, numbers;
    readonly ConstructorInfo ctor;
    readonly MethodInfo scope, eligible, lookup, restore, apply, register;
    readonly PropertyInfo component, original, behaviour, templated, only, template;

    static T Require<T>(T? item, string name) where T:class =>
        item ?? throw new MissingMemberException(name);

    public Bridge()
    {
        var asm = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "XUnity.AutoTranslator.Plugin.Core");
        Type Core(string n) => asm.GetType("XUnity.AutoTranslator.Plugin.Core." + n, true)!;
        FieldInfo Field(Type t,string n) => Require(t.GetField(n,Flags),n);
        PropertyInfo Prop(Type t,string n) => Require(t.GetProperty(n,Flags),n);
        MethodInfo Method(Type t,string n,params Type[] args) => Require(t.GetMethod(n,Flags,null,args,null),n);
        var plugin = Core("AutoTranslationPlugin");
        var settings = Core("Configuration.Settings");
        var key = Core("UntranslatedText");
        var ctx = Core("ComponentTranslationContext");
        var tc = Core("TextTranslationCache");
        current = Field(plugin,"Current");
        cache = Field(plugin,"TextCache");
        whitespace = Field(settings,"FromLanguageUsesWhitespaceBetweenWords");
        numbers = Field(settings,"TemplateAllNumberAway");
        ctor = Require(key.GetConstructor(Flags,null,new[]{S,B,B,B,B,B},null),"UntranslatedText");
        templated = Prop(key,"IsTemplated");
        only = Prop(key,"IsOnlyTemplate");
        template = Prop(key,"TemplatedOriginal_Text");
        restore = Method(key,"Untemplate",S);
        scope = Method(asm.GetType("XUnity.AutoTranslator.Plugin.Utilities.TranslationScopeHelper",true)!,"GetScope",typeof(object));
        eligible = Method(tc,"IsTranslatable",S,B,I);
        lookup = Method(tc,"TryGetTranslation",key,B,B,I,S.MakeByRefType());
        component = Prop(ctx,"Component");
        original = Prop(ctx,"OriginalText");
        behaviour = Prop(ctx,"Behaviour");
        apply = Method(ctx,"OverrideTranslatedText",S);
        register = Method(Core("ITranslator"),"RegisterOnTranslatingCallback",typeof(Action<>).MakeGenericType(ctx));
    }

    object Instance => Require(current.GetValue(null),"XUAT Current");
    public void Register()
    {
        Require(cache.GetValue(Instance),"TextCache");
        var action = Delegate.CreateDelegate(register.GetParameters()[0].ParameterType,
            AccessTools.Method(typeof(Bridge),nameof(OnText)));
        register.Invoke(Instance,new object[]{action});
    }

    static void OnText(object context) => Plugin.Run(p => p.Translator.Handle(context,p));
    void Handle(object ctx,Plugin p)
    {
        if (component.GetValue(ctx) is not UnityEngine.Component label || !label) return;
        var entry = p.Find(label);
        if (entry == null) return;
        bool match = (string?)original.GetValue(ctx) == entry.Text.Original;
        var mode = behaviour.GetValue(ctx)?.ToString();
        entry.Seen = true;
        p.Trace($"callback match={match} behaviour={mode}");
        if (p.Passive || !match || mode != "Default") return;
        var tc = Require(cache.GetValue(Instance),"TextCache");
        var id = scope.Invoke(null,new object[]{label});
        bool Allowed(object? t) => (bool)eligible.Invoke(tc,new[]{t,false,id})!;
        string? Lookup(string text)
        {
            if (!Allowed(text)) return null;
            var k = ctor.Invoke(new[]{text,(object)false,true,whitespace.GetValue(null),true,numbers.GetValue(null)});
            if ((bool)only.GetValue(k)! || ((bool)templated.GetValue(k)! && !Allowed(template.GetValue(k)))) return null;
            object?[] args = {k,false,false,id,null};
            if (!(bool)lookup.Invoke(tc,args)! || args[4] is not string value) return null;
            var result = (string?)restore.Invoke(k,new object[]{value});
            if (result?.Contains("{{") == true) throw new InvalidDataException("Unresolved substitution");
            return result;
        }
        var translation = entry.Text.Resolve(Lookup,p.Trace);
        if (translation != null) apply.Invoke(ctx,new object[]{translation});
    }
}
