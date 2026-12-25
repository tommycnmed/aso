using System;

namespace AppCore.Application.Behaviours;

[AttributeUsage(AttributeTargets.Property)]
public sealed class SkipTrimAttribute : Attribute { }
