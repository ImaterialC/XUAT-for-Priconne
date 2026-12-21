using System;
using System.Reflection;
using HarmonyLib;
using Priconne.Redirector.Core.Diagnostics;
using Priconne.Redirector.Core.Story;
using PrincessRedirector.Configuration;
using PrincessRedirector.Diagnostics;

namespace PrincessRedirector.Hooks
{
    internal static class StorySanitizerHooks
    {
        private static RedirectorLog? _log;

        private static PropertyInfo? _listCountProp;
        private static MethodInfo? _listGetItemMethod;
        private static PropertyInfo? _commandNumberProp;
        private static PropertyInfo? _commandArgsProp;
        private static PropertyInfo? _argsCountProp;
        private static MethodInfo? _argsGetItemMethod;
        private static MethodInfo? _argsSetItemMethod;
        private static bool _metadataResolved;

        public static void Register(
            Harmony harmony,
            RedirectorConfig config,
            RedirectorLog log,
            RedirectorHealthReport report)
        {
            _log = log;

            DefensivePatchRunner.TryPatch(
                harmony,
                report,
                log,
                "StorySanitizer",
                config.EnableStorySanitizer.Value,
                "Elements.Parser",
                t => t.GetMethod("ConvertBinaryToCommandList", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic),
                postfix: new HarmonyMethod(typeof(StorySanitizerHooks), nameof(Postfix_ConvertBinaryToCommandList)));
        }

        private static void Postfix_ConvertBinaryToCommandList(object? __result)
        {
            if (__result == null)
            {
                return;
            }

            try
            {
                if (!_metadataResolved && !ResolveAccessors(__result.GetType()))
                {
                    return;
                }

                if (_listCountProp == null || _listGetItemMethod == null ||
                    _commandNumberProp == null || _commandArgsProp == null ||
                    _argsCountProp == null || _argsGetItemMethod == null || _argsSetItemMethod == null)
                {
                    return;
                }

                object? countObj = _listCountProp.GetValue(__result);
                if (countObj is not int count || count <= 0)
                {
                    return;
                }

                var indexBuffer = new object[1];
                var setBuffer = new object[2];

                for (int i = 0; i < count; i++)
                {
                    indexBuffer[0] = i;
                    object? cmd = _listGetItemMethod.Invoke(__result, indexBuffer);
                    if (cmd == null)
                    {
                        continue;
                    }

                    object? args = _commandArgsProp.GetValue(cmd);
                    if (args == null)
                    {
                        continue;
                    }

                    object? argCountObj = _argsCountProp.GetValue(args);
                    if (argCountObj is not int argCount || argCount <= 0)
                    {
                        continue;
                    }

                    object? numObj = _commandNumberProp.GetValue(cmd);
                    int commandNumber = numObj is int n ? n : -1;

                    StoryCommandSanitizer.SanitizeCommand(
                        commandNumber,
                        argCount,
                        argIndex =>
                        {
                            indexBuffer[0] = argIndex;
                            return _argsGetItemMethod.Invoke(args, indexBuffer) as string;
                        },
                        (argIndex, newValue) =>
                        {
                            setBuffer[0] = argIndex;
                            setBuffer[1] = newValue;
                            _argsSetItemMethod.Invoke(args, setBuffer);
                        });
                }
            }
            catch (Exception ex)
            {
                _log?.ErrorOnce(
                    "story_sanitizer_runtime",
                    "StorySanitizer",
                    "Runtime failure sanitizing story command list",
                    cause: $"{ex.GetType().Name}: {ex.Message}",
                    action: "Leaving remaining commands unmodified");
            }
        }

        private static bool ResolveAccessors(Type commandListType)
        {
            try
            {
                _listCountProp = commandListType.GetProperty("Count", BindingFlags.Instance | BindingFlags.Public);
                _listGetItemMethod = commandListType.GetMethod("get_Item", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(int) }, null);
                Type? cmdType = _listGetItemMethod?.ReturnType;
                if (cmdType == null)
                {
                    _log?.ErrorOnce("sanitizer_cmd_meta", "StorySanitizer", "Could not resolve CommandStruct type", cause: "get_Item missing", action: "Story sanitization disabled");
                    return false;
                }

                _commandNumberProp = cmdType.GetProperty("Number", BindingFlags.Instance | BindingFlags.Public);
                _commandArgsProp = cmdType.GetProperty("Args", BindingFlags.Instance | BindingFlags.Public);
                Type? argsType = _commandArgsProp?.PropertyType;
                if (argsType == null)
                {
                    _log?.ErrorOnce("sanitizer_args_meta", "StorySanitizer", "Could not resolve CommandStruct.Args type", cause: "Args property missing", action: "Story sanitization disabled");
                    return false;
                }

                _argsCountProp = argsType.GetProperty("Count", BindingFlags.Instance | BindingFlags.Public);
                _argsGetItemMethod = argsType.GetMethod("get_Item", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(int) }, null);
                _argsSetItemMethod = argsType.GetMethod("set_Item", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(int), typeof(string) }, null);

                _metadataResolved = _listCountProp != null && _listGetItemMethod != null &&
                                    _commandNumberProp != null && _commandArgsProp != null &&
                                    _argsCountProp != null && _argsGetItemMethod != null && _argsSetItemMethod != null;

                if (!_metadataResolved)
                {
                    _log?.ErrorOnce("sanitizer_incomplete", "StorySanitizer", "Incomplete CommandStruct metadata", cause: "One or more expected properties/indexers missing", action: "Story sanitization disabled");
                }

                return _metadataResolved;
            }
            catch (Exception ex)
            {
                _log?.ErrorOnce("sanitizer_meta_ex", "StorySanitizer", "Failed resolving story command metadata", cause: $"{ex.GetType().Name}: {ex.Message}", action: "Story sanitization disabled");
                return false;
            }
        }
    }
}
