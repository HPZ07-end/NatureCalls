#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace NatureCalls.Tests
{
    // The Editor ignores Screen.SetResolution. Use temporary fixed Game View presets,
    // restoring the selected preset even if a capture fails.
    static class AnnalsScreenChecks
    {
        const BindingFlags Members=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        static object Invoke(object target,string method,params object[] args)=>
            target.GetType().GetMethod(method,Members).Invoke(target,args);

        internal static IEnumerator Capture(string prefix="")
        {
            var directory=Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH");
            if(Application.isBatchMode || string.IsNullOrEmpty(directory))yield break;
            var assembly=typeof(EditorWindow).Assembly;
            var viewType=assembly.GetType("UnityEditor.GameView");
            var sizesType=assembly.GetType("UnityEditor.GameViewSizes");
            var sizeType=assembly.GetType("UnityEditor.GameViewSize");
            var kind=assembly.GetType("UnityEditor.GameViewSizeType");
            var selected=viewType?.GetProperty("selectedSizeIndex",Members);
            if(selected==null || !selected.CanWrite || sizesType==null || sizeType==null || kind==null)yield break;
            var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes=singleton.GetProperty("instance",BindingFlags.Public|BindingFlags.Static).GetValue(null);
            var group=Invoke(sizes,"GetGroup",GameViewSizeGroupType.Standalone);
            var window=EditorWindow.GetWindow(viewType);
            int previous=(int)selected.GetValue(window);
            foreach(var pair in new[]{(1280,720),(1600,900),(1920,1080),(2560,1440),(1920,1200),(2520,1080)})
            {
                var preset=Activator.CreateInstance(sizeType,Members,null,new object[]{Enum.Parse(kind,"FixedResolution"),pair.Item1,pair.Item2,"Annals QA"},null);
                int index=(int)Invoke(group,"GetTotalCount");
                Invoke(group,"AddCustomSize",preset);
                try
                {
                    selected.SetValue(window,index);window.Repaint();
                    yield return new WaitForSecondsRealtime(.5f);
                    string name=$"{prefix}size-{Screen.width}x{Screen.height}.png";
                    ScreenCapture.CaptureScreenshot(Path.Combine(directory,name));
                    yield return null;yield return null;
                }
                finally
                {
                    selected.SetValue(window,previous);
                    Invoke(group,"RemoveCustomSize",index);
                    window.Repaint();
                }
            }
        }
    }
}
#endif
