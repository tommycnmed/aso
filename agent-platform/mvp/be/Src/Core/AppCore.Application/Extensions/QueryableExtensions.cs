using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.RegularExpressions;

namespace AppCore.Application.Extensions
{
    public static class QueryableExtensions
    {
        public static ProjectionExpression<TSource> Project<TSource>(this IQueryable<TSource> source)
        {
            return new ProjectionExpression<TSource>(source);
        }

        public static IQueryable<T> OrderByDynamic<T>(this IQueryable<T> source, string? sortBy, bool? isDesc, IDictionary<string, string>? mapping = null)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (string.IsNullOrWhiteSpace(sortBy)) return source;

            if (mapping != null && mapping.TryGetValue(sortBy, out var mapped))
            {
                sortBy = mapped;
            }

            if (!Regex.IsMatch(sortBy, "^[A-Za-z0-9_.]+$"))
                return source;

            var props = sortBy.Split('.', StringSplitOptions.RemoveEmptyEntries);
            if (props.Length == 0) return source;

            var param = Expression.Parameter(typeof(T), "e");
            Expression property = param;
            Type propertyType = typeof(T);

            foreach (var propName in props)
            {
                var pi = propertyType.GetProperty(propName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
                if (pi == null)
                {
                    return source;
                }

                property = Expression.Property(property, pi);
                propertyType = pi.PropertyType;
            }

            var delegateType = typeof(Func<,>).MakeGenericType(typeof(T), propertyType);
            var lambda = Expression.Lambda(delegateType, property, param);

            string methodName = (isDesc == true) ? "OrderByDescending" : "OrderBy";

            var queryableType = typeof(Queryable);
            var method = queryableType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                                      .Where(m => m.Name == methodName && m.GetParameters().Length == 2)
                                      .FirstOrDefault();
            if (method == null) return source;

            var genericMethod = method.MakeGenericMethod(typeof(T), propertyType);

            var result = genericMethod.Invoke(null, new object[] { source, lambda });
            return result as IQueryable<T> ?? source;
        }

        public static IQueryable<T> OrderByDynamicIgnoreCase<T>(this IQueryable<T> source, string? sortBy, bool? isDesc)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (string.IsNullOrWhiteSpace(sortBy)) return source;

            if (!Regex.IsMatch(sortBy, @"^[A-Za-z0-9_\- .]+$"))
                return source;

            var props = sortBy.Split('.', StringSplitOptions.RemoveEmptyEntries);
            if (props.Length == 0) return source;

            var param = Expression.Parameter(typeof(T), "e");
            Expression property = param;
            Type propertyType = typeof(T);

            foreach (var rawSegment in props)
            {
                var segment = rawSegment.Trim();
                var pi = FindPropertyIgnoreVariants(propertyType, segment);
                if (pi == null)
                {
                    return source;
                }

                property = Expression.Property(property, pi);
                propertyType = pi.PropertyType;
            }

            var delegateType = typeof(Func<,>).MakeGenericType(typeof(T), propertyType);
            var lambda = Expression.Lambda(delegateType, property, param);

            string methodName = (isDesc == true) ? "OrderByDescending" : "OrderBy";

            var queryableType = typeof(Queryable);
            var method = queryableType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                                      .Where(m => m.Name == methodName && m.GetParameters().Length == 2)
                                      .FirstOrDefault();
            if (method == null) return source;

            var genericMethod = method.MakeGenericMethod(typeof(T), propertyType);

            var result = genericMethod.Invoke(null, new object[] { source, lambda });
            return result as IQueryable<T> ?? source;
        }

        private static PropertyInfo? FindPropertyIgnoreVariants(Type type, string name)
        {
            if (type == null) return null;
            if (string.IsNullOrWhiteSpace(name)) return null;

            var pi = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
            if (pi != null) return pi;

            var pascal = ToPascalCase(name);
            pi = type.GetProperty(pascal, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
            if (pi != null) return pi;

            var norm = Normalize(name);
            foreach (var candidate in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (Normalize(candidate.Name).Equals(norm, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }

            return null;
        }

        private static string ToPascalCase(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return s;
            var parts = s.Split(new[] { '_', '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i];
                if (p.Length == 0) continue;
                parts[i] = char.ToUpperInvariant(p[0]) + (p.Length > 1 ? p.Substring(1) : string.Empty);
            }
            return string.Concat(parts);
        }

        private static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return s ?? string.Empty;
            var arr = s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray();
            return new string(arr);
        }
    }

    public class ProjectionExpression<TSource>
    {
        private static readonly Dictionary<string, Expression> ExpressionCache = new Dictionary<string, Expression>();

        private readonly IQueryable<TSource> _source;

        public ProjectionExpression(IQueryable<TSource> source)
        {
            _source = source;
        }

        public IQueryable<TDest> To<TDest>()
        {
            var queryExpression = GetCachedExpression<TDest>() ?? BuildExpression<TDest>();

            return _source.Select(queryExpression);
        }

        private static Expression<Func<TSource, TDest>>? GetCachedExpression<TDest>()
        {
            var key = GetCacheKey<TDest>();

            return ExpressionCache.ContainsKey(key) ? ExpressionCache[key] as Expression<Func<TSource, TDest>> : null;
        }

        private static Expression<Func<TSource, TDest>> BuildExpression<TDest>()
        {
            var sourceProperties = typeof(TSource).GetProperties();
            var destinationProperties = typeof(TDest).GetProperties().Where(dest => dest.CanWrite);
            var parameterExpression = Expression.Parameter(typeof(TSource), "src");

            var bindings = destinationProperties
                .Select(destinationProperty => BuildBinding(parameterExpression, destinationProperty, sourceProperties))
                .Where(binding => binding != null);

            var expression = Expression.Lambda<Func<TSource, TDest>>(Expression.MemberInit(Expression.New(typeof(TDest)), bindings), parameterExpression);

            var key = GetCacheKey<TDest>();

            ExpressionCache.Add(key, expression);

            return expression;
        }

        private static MemberAssignment BuildBinding(Expression parameterExpression, MemberInfo destinationProperty, IEnumerable<PropertyInfo> sourceProperties)
        {
            var sourceProperty = sourceProperties.FirstOrDefault(src => src.Name == destinationProperty.Name);

            if (sourceProperty != null)
            {
                return Expression.Bind(destinationProperty, Expression.Property(parameterExpression, sourceProperty));
            }

            var propertyNames = SplitCamelCase(destinationProperty.Name);

            if (propertyNames.Length == 2)
            {
                sourceProperty = sourceProperties.FirstOrDefault(src => src.Name == propertyNames[0]);

                if (sourceProperty != null)
                {
                    var sourceChildProperty = sourceProperty.PropertyType.GetProperties().FirstOrDefault(src => src.Name == propertyNames[1]);

                    if (sourceChildProperty != null)
                    {
                        return Expression.Bind(destinationProperty, Expression.Property(Expression.Property(parameterExpression, sourceProperty), sourceChildProperty));
                    }
                }
            }

            return null!;
        }

        private static string GetCacheKey<TDest>()
        {
            return string.Concat(typeof(TSource).FullName, typeof(TDest).FullName);
        }

        private static string[] SplitCamelCase(string input)
        {
            return Regex.Replace(input, "([A-Z])", " $1", RegexOptions.Compiled).Trim().Split(' ');
        }
    }
}