using AppCore.Application.Interfaces;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Behaviours;

public class TrimStringBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    public async Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken = default)
    {
        TrimStrings(request);
        return await next();
    }

    private static void TrimStrings(object? obj, HashSet<object>? visited = null)
    {
        if (obj is null)
        {
            return;
        }

        var type = obj.GetType();

        if (type.IsValueType || type == typeof(string))
        {
            return;
        }

        visited ??= new HashSet<object>(ReferenceEqualityComparer.Instance);

        if (!visited.Add(obj))
        {
            return;
        }

        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0);

        foreach (var property in properties)
        {
            if (property.GetCustomAttribute<SkipTrimAttribute>() is not null)
            {
                continue;
            }

            if (property.PropertyType == typeof(string))
            {
                TrimStringProperty(obj, property);
            }
            else if (!property.PropertyType.IsValueType)
            {
                TrimComplexProperty(obj, property, visited);
            }
        }
    }

    private static void TrimStringProperty(object obj, PropertyInfo property)
    {
        if (!property.CanWrite)
        {
            return;
        }

        var value = (string?)property.GetValue(obj);
        if (value is not null)
        {
            property.SetValue(obj, value.Trim());
        }
    }

    private static void TrimComplexProperty(object obj, PropertyInfo property, HashSet<object> visited)
    {
        var value = property.GetValue(obj);
        if (value is null)
        {
            return;
        }

        if (value is IEnumerable enumerable)
        {
            TrimEnumerable(enumerable, visited);
        }
        else
        {
            TrimStrings(value, visited);
        }
    }

    private static void TrimEnumerable(IEnumerable enumerable, HashSet<object> visited)
    {
        if (enumerable is IList<string> stringList)
        {
            for (int i = 0; i < stringList.Count; i++)
            {
                if (stringList[i] is not null)
                {
                    stringList[i] = stringList[i].Trim();
                }
            }

            return;
        }

        foreach (var item in enumerable)
        {
            if (item is not null && !item.GetType().IsValueType && item is not string)
            {
                TrimStrings(item, visited);
            }
        }
    }
}
