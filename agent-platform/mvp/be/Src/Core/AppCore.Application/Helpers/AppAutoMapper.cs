using Mapster;
using System.Collections.Generic;

namespace AppCore.Application.Helpers
{
    public static class AppAutoMapper
    {
        public static TDestination? AutoMap<TSource, TDestination>(TSource? source)
        {
            if (source == null) return default;
            return source.Adapt<TDestination>();
        }

        public static List<TDestination>? AutoMap<TSource, TDestination>(List<TSource>? source)
        {
            if (source == null) return default;
            return source.Adapt<List<TDestination>>();
        }
    }
}