using System;
using System.Collections.Concurrent;
using BepInEx.Logging;
using Priconne.Redirector.Core.Diagnostics;

namespace PrincessRedirector.Diagnostics
{
    internal sealed class RedirectorLog
    {
        private readonly ManualLogSource _logger;
        private readonly ConcurrentDictionary<string, byte> _seenRateLimitedKeys =
            new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        public RedirectorLog(ManualLogSource logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public void Info(string module, string message, string? file = null, string? cause = null, string? action = null)
        {
            _logger.LogInfo(RedirectorLogFormatter.FormatEvent(module, message, file, cause, action));
        }

        public void Warn(string module, string message, string? file = null, string? cause = null, string? action = null)
        {
            _logger.LogWarning(RedirectorLogFormatter.FormatEvent(module, message, file, cause, action));
        }

        public void Error(string module, string message, string? file = null, string? cause = null, string? action = null)
        {
            _logger.LogError(RedirectorLogFormatter.FormatEvent(module, message, file, cause, action));
        }

        public void WarnOnce(string rateKey, string module, string message, string? file = null, string? cause = null, string? action = null)
        {
            if (_seenRateLimitedKeys.TryAdd(rateKey, 0))
            {
                Warn(module, message, file, cause, action);
            }
        }

        public void ErrorOnce(string rateKey, string module, string message, string? file = null, string? cause = null, string? action = null)
        {
            if (_seenRateLimitedKeys.TryAdd(rateKey, 0))
            {
                Error(module, message, file, cause, action);
            }
        }

        public void RawInfo(string formattedLine)
        {
            _logger.LogInfo(formattedLine);
        }

        public void RawWarn(string formattedLine)
        {
            _logger.LogWarning(formattedLine);
        }

        public void ResetRateLimits()
        {
            _seenRateLimitedKeys.Clear();
        }
    }
}
