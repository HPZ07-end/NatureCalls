using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace NatureCalls.UI
{
    public sealed class PalaceRoundView : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => Hud.Register<PalaceRoundView>(rules => rules.Palace);

        public const float MapWidth=260,MapHeight=198;
        public Material ObserverMaterial;
        private PalaceRound round;
        private Playground world;
        private Canvas canvas;
        private Font font;
        private Text timer,suspicionText,collapseText,observerText,resultTitle,resultReason;
        private Text controls, leftHand, rightHand;
        private Image suspicionFill,collapseFill;
        private GameObject result;
        private RectTransform map;
        private Sprite circle;
        private Material eyeMaterial;
        private readonly Dictionary<Movement,Image> players=new();
        private readonly Dictionary<RepairPoint,Text> faults=new();
        public int PlayerMarkers=>players.Count;
        public int FaultMarkers=>faults.Count(pair=>pair.Key!=null && pair.Key.State!=RepairState.Normal);
        public bool ResultVisible=>result!=null && result.activeSelf;
        public static Vector2 MapPosition(Vector3 world)=>new((world.x+29)/58*MapWidth,world.z/50*MapHeight);
        private void Start()
        {
            round=GetComponent<PalaceRound>();world=Hud.World;
            if(RuntimeMode.Dedicated || !Hud.Visible<PalaceRoundView>()){enabled=false;return;}
            font=NatureCalls.UI.HandwritingFont.Shared;
            var hud=new GameObject("Palace runtime HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            hud.transform.SetParent(transform,false);canvas=hud.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=world.Camera.Output;canvas.planeDistance=.5f;canvas.sortingOrder=150;
            var scaler=hud.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
            var root=hud.GetComponent<RectTransform>();
            Image(Rect(root,"Meters panel",new Vector2(0,1),new Vector2(0,1),new Vector2(10,-49),new Vector2(250,155)),new Color(.07f,.09f,.13f,.9f));
            suspicionFill=Bar(root,"怀疑值",new Vector2(20,-58),new Color(1,.7f,.24f),out suspicionText);
            collapseFill=Bar(root,"崩坏值",new Vector2(20,-106),new Color(.9f,.23f,.28f),out collapseText);
            timer=Label(root,"Timer",new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-18),new Vector2(240,40),30);timer.alignment=TextAnchor.MiddleCenter;
            observerText=Label(root,"Observer",new Vector2(0,1),new Vector2(0,1),new Vector2(20,-153),new Vector2(330,52),18);
            var bottom = new Vector2(.5f, 0);
            controls = Label(root, "Palace controls", bottom, bottom, new Vector2(0, 14), new Vector2(680, 26), 16);
            controls.alignment = TextAnchor.MiddleCenter;
            leftHand = HandLabel(root, "左手");
            rightHand = HandLabel(root, "右手");
            var panel=Rect(root,"Live map",Vector2.one,Vector2.one,new Vector2(-18,-18),new Vector2(280,244));Image(panel,new Color(.07f,.09f,.13f,.94f));
            Label(panel,"Map legend",new Vector2(0,1),new Vector2(0,1),new Vector2(10,-5),new Vector2(260,27),16).text="PALACE   ○ 玩家   × 维修";
            map=Rect(panel,"Map",new Vector2(0,1),new Vector2(0,1),new Vector2(10,-34),new Vector2(MapWidth,MapHeight));
            foreach(Transform room in transform)
            {
                var floor=room.Find("Floor");if(floor==null || floor.GetComponent<Renderer>()==null)continue;
                var b=floor.GetComponent<Renderer>().bounds;var min=MapPosition(b.min);var max=MapPosition(b.max);
                var area=Rect(map,room.name,Vector2.zero,Vector2.zero,min+Vector2.one*.5f,max-min-Vector2.one);
                Image(area,new Color(.82f,.78f,.66f));
            }
            var tex=new Texture2D(24,24,TextureFormat.RGBA32,false);var pixels=new Color[24*24];
            for(int y=0;y<24;y++)for(int x=0;x<24;x++)pixels[y*24+x]=new Color(1,1,1,Mathf.Clamp01((11.5f-Vector2.Distance(new Vector2(x,y),Vector2.one*11.5f))*2));
            tex.SetPixels(pixels);tex.Apply();circle=Sprite.Create(tex,new Rect(0,0,24,24),Vector2.one*.5f);
            result=Rect(root,"Round result",Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero).gameObject;
            var stretch=result.GetComponent<RectTransform>();stretch.anchorMax=Vector2.one;stretch.offsetMin=stretch.offsetMax=Vector2.zero;Image(stretch,new Color(.015f,.025f,.04f,.93f));
            var card=Rect(stretch,"Result card",Vector2.one*.5f,Vector2.one*.5f,Vector2.zero,new Vector2(520,260));Image(card,new Color(.08f,.1f,.15f));
            resultTitle=Label(card,"Title",Vector2.one*.5f,Vector2.one*.5f,new Vector2(0,72),new Vector2(460,60),38);resultTitle.alignment=TextAnchor.MiddleCenter;
            resultReason=Label(card,"Reason",Vector2.one*.5f,Vector2.one*.5f,new Vector2(0,8),new Vector2(460,60),22);resultReason.alignment=TextAnchor.MiddleCenter;
            var buttonRect=Rect(card,"Return",Vector2.one*.5f,Vector2.one*.5f,new Vector2(0,-79),new Vector2(220,42));Image(buttonRect,new Color(.25f,.36f,.43f));
            buttonRect.GetComponent<Image>().raycastTarget=true;
            var button=buttonRect.gameObject.AddComponent<Button>();button.onClick.AddListener(()=>
            {if(Network.LobbyRoom.Current!=null && Match.Mode==MatchMode.Networked)Network.LobbyRoom.Current.ReturnFromPalace();else FindFirstObjectByType<MatchExit>()?.Exit();});
            var caption=Label(buttonRect,"Caption",Vector2.one*.5f,Vector2.one*.5f,Vector2.zero,new Vector2(220,42),20);caption.text="返回准备房";caption.alignment=TextAnchor.MiddleCenter;
            result.SetActive(false);BuildEyes();
        }
        private RectTransform Rect(Transform parent,string name,Vector2 anchor,Vector2 pivot,Vector2 position,Vector2 size)
        {
            var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();t.SetParent(parent,false);t.anchorMin=t.anchorMax=anchor;t.pivot=pivot;t.anchoredPosition=position;t.sizeDelta=size;return t;
        }
        private Image Image(RectTransform rect,Color color){var image=rect.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;}
        private Text Label(Transform parent,string name,Vector2 anchor,Vector2 pivot,Vector2 position,Vector2 size,int fontSize)
        {
            var label=Rect(parent,name,anchor,pivot,position,size).gameObject.AddComponent<Text>();label.font=font;label.fontSize=fontSize;label.color=new Color(.96f,.94f,.85f);label.raycastTarget=false;return label;
        }
        private Image Bar(Transform root,string name,Vector2 position,Color color,out Text text)
        {
            text=Label(root,name,new Vector2(0,1),new Vector2(0,1),position,new Vector2(240,24),18);
            var back=Rect(root,name+" track",new Vector2(0,1),new Vector2(0,1),position+Vector2.down*25,new Vector2(220,13));Image(back,new Color(.09f,.12f,.16f,.95f));
            var fill=Rect(back,"Fill",new Vector2(0,.5f),new Vector2(0,.5f),Vector2.zero,new Vector2(220,13));var image=Image(fill,color);return image;
        }
        private Text HandLabel(RectTransform root, string name)
        {
            var center = new Vector2(.5f, .5f);
            var label = Label(root, name, center, center, Vector2.zero, new Vector2(100, 24), 15);
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            return label;
        }

        private void UpdateHandLabel(Text label, Input.PlayerInput input, bool left)
        {
            label.enabled = false;
            var camera = canvas.worldCamera;
            if (camera == null || input == null || !input.TryGetHand(left, out var point, out var ready, out _)) return;
            var screen = camera.WorldToScreenPoint(point);
            if (screen.z <= 0) return;
            var root = (RectTransform)canvas.transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, camera, out var position)) return;
            label.rectTransform.anchoredPosition = position;
            var prompt = input.HandPrompt(left);
            if (prompt.Length == 0) return;
            label.text = label.name + " · " + prompt;
            label.color = ready ? Crosshair.Ready : Crosshair.Idle;
            label.enabled = true;
        }

        private void LateUpdate()
        {
            if (canvas == null) return;
            var target = world.Camera.Target;
            var input = !round.Ended && target != null ? target.GetComponent<Input.PlayerInput>() : null;
            UpdateHandLabel(leftHand, input, true);
            UpdateHandLabel(rightHand, input, false);
            controls.enabled = input != null;
            if (input == null) return;
            var gait = target.GetComponent<Gait>();
            controls.text = gait != null && gait.Prompt.Length > 0 ? gait.Prompt : input.ToiletPrompt.Length > 0 ? input.ToiletPrompt : input.HoldingUrine || input.HoldingBowel
                ? (input.HoldingUrine ? "正在憋尿  " : "") + (input.HoldingBowel ? "正在憋便" : "")
                : (input.Reversing ? "后退" : "前进") + " · W/S 方向   A/D 迈步   左 Ctrl 下蹲   双键下拉脱裤/上拉提裤   空格/左 Shift 忍耐";
        }

        private void Update()
        {
            if(canvas==null || round==null)return;
            canvas.worldCamera=world.Camera.Output;
            suspicionText.text=$"怀疑值  {round.Suspicion:0}%";collapseText.text=$"崩坏值  {round.Collapse:0}%";
            suspicionFill.rectTransform.sizeDelta=new Vector2(220*round.Suspicion/100,13);collapseFill.rectTransform.sizeDelta=new Vector2(220*round.Collapse/100,13);
            timer.text=RoundClock.Format(round.Remaining);observerText.text=round.EyeAlpha>0 ? "观展人正在注视\n请保持静止" : "";
            if(eyeMaterial!=null)eyeMaterial.SetFloat("_Opacity",round.EyeAlpha);
            foreach(var p in FindObjectsByType<Movement>(FindObjectsSortMode.None))
            {
                if(!players.TryGetValue(p,out var marker)){marker=Image(Rect(map,p.name,Vector2.zero,Vector2.one*.5f,Vector2.zero,Vector2.one*9),p.Controlled?Color.cyan:Color.white);marker.sprite=circle;players[p]=marker;}
                marker.rectTransform.anchoredPosition=MapPosition(p.transform.position);
                marker.color=p.Controlled?Color.cyan:Color.white;
            }
            foreach(var dead in players.Keys.Where(p=>p==null).ToArray()){if(players[dead]!=null)Object.Destroy(players[dead].gameObject);players.Remove(dead);}
            foreach(var point in FindObjectsByType<RepairPoint>(FindObjectsSortMode.None))
            {
                if(!faults.TryGetValue(point,out var marker)){marker=Label(map,point.name,Vector2.zero,Vector2.one*.5f,Vector2.zero,new Vector2(18,21),20);marker.text="×";marker.alignment=TextAnchor.MiddleCenter;faults[point]=marker;}
                marker.rectTransform.anchoredPosition=MapPosition(point.AimPoint);marker.color=point.State==RepairState.Repairing?new Color(1,.7f,.1f):new Color(.95f,.12f,.15f);marker.gameObject.SetActive(point.State!=RepairState.Normal);
            }
            result.SetActive(round.Ended);
            if(round.Ended){resultTitle.text=round.Phase==PalaceRoundPhase.Failed?"游戏失败":"守护成功";resultReason.text=round.ResultText;}
        }
        private void BuildEyes()
        {
            if(ObserverMaterial==null)return;
            eyeMaterial=new Material(ObserverMaterial);
            foreach(Transform room in transform)
            {
                var ceiling=room.Find("Ceiling");if(ceiling==null)continue;
                var b=ceiling.GetComponent<Renderer>().bounds;
                var eye=GameObject.CreatePrimitive(PrimitiveType.Quad);eye.name="Observer eye";eye.transform.SetParent(transform,true);
                var center=b.center;
                var shell=transform.Find("Palace art/"+room.name+"/Vault");
                float surface=shell==null ? b.min.y : b.min.y-3f*shell.localScale.y;
                if(b.size.x>b.size.z)center.x=Mathf.Lerp(b.min.x,b.max.x,.3f);else center.z=Mathf.Lerp(b.min.z,b.max.z,.3f);
                Object.Destroy(eye.GetComponent<Collider>());eye.transform.SetPositionAndRotation(new Vector3(center.x,surface-.085f,center.z),Quaternion.Euler(-90,0,0));
                float width=Mathf.Min(5,Mathf.Min(b.size.x-.2f,b.size.z-.2f));eye.transform.localScale=new Vector3(width,width*.55f,1);eye.GetComponent<Renderer>().sharedMaterial=eyeMaterial;
            }
        }
        private void OnDestroy(){if(eyeMaterial!=null)Object.Destroy(eyeMaterial);if(circle!=null){Object.Destroy(circle.texture);Object.Destroy(circle);}}
    }
}
