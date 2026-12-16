using Microsoft.AspNetCore.Cors;

namespace WebSpark.Portal.Utilities;

/// <summary>
/// Marks a read action on a management API that published sites call without signing in, from any origin.
/// Every action without this attribute keeps the controller's Admin policy. An administrator who is
/// signed in is still recognized, so the action can return more to them.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PublicReadAttribute() : EnableCorsAttribute(WebSparkModules.PublicReadCorsPolicy);
