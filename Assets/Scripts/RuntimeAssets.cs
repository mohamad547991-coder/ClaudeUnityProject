using System.Collections.Generic;
using UnityEngine;
namespace CuratorStudy
{
    public static class RuntimeAssets
    {
        static readonly HashSet<Object> owned = new HashSet<Object>();
        public static T Own<T>(T asset) where T : Object { if(asset!=null) owned.Add(asset); return asset; }
        public static void Release()
        {
            foreach(Object asset in owned) if(asset!=null) Object.Destroy(asset);
            owned.Clear(); Build.ClearCache();
        }
    }
}
