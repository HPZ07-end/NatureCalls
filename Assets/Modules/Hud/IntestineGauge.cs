using NatureCalls.Core;
using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    /// <summary>Read-only right-hand projection. Empty cells remain visible between portions.</summary>
    public sealed class IntestineGauge : MaskableGraphic
    {
        public float Fill { get; private set; }
        public StoolKind Kind { get; private set; }
        public float Alarm { get; private set; }
        private BowelState state;

        public static readonly Color AlarmColor = new(1f,.35f,.22f);
        private static readonly Color Rose = new(.94f,.50f,.43f);
        private static readonly Color Rim = new(.24f,.09f,.11f);
        private static readonly Color Honey = new(1f,.79f,.45f);
        private const int Samples = Bowel.Capacity * 4;
        private const int Sides = 16;
        private readonly Vector2[] path = new Vector2[Samples+1];
        private readonly Vector2[] axes = new Vector2[Samples+1];
        private readonly float[] radii = new float[Samples+1];
        private Vector2 dimensions;
        private Color identity = Honey;
        public void SetIdentity(Color value)
        {
            if (value == identity) return;
            identity = value;
            SetVerticesDirty();
        }

        private void Update()
        {
            if (state.Contracting || Alarm > 0 || Kind == StoolKind.Loose && Fill > 0) SetVerticesDirty();
        }

        public void Set(BowelState next, StoolKind kind)
        {
            if (next.Cells == state.Cells && next.WaveTicks == state.WaveTicks &&
                next.Urge == state.Urge && next.Pain == state.Pain && Kind == kind) return;
            state = next;
            Kind = kind;
            Alarm = next.Pain ? 1 : 1 - Mathf.Exp(-next.Urge / (float)Bowel.Threshold);
            int count = 0;
            for (ulong cells = next.Cells; cells != 0; cells &= cells - 1) count++;
            Fill = count / (float)Bowel.Capacity;
            SetVerticesDirty();
        }

        // Five rounded bends joined by short straight runs. Distance along the path, not
        // screen height, maps to the simulation's 64 cells. Cache the local frames.
        private void Layout(Rect rect)
        {
            if (dimensions == rect.size) return;
            dimensions = rect.size;
            float bend = (rect.height - 72) / 10;
            float run = Mathf.Max(12,rect.width - 2 * (bend + 34));
            float arc = Mathf.PI * bend;
            for (int i=0;i<=Samples;i++)
            {
                float t = i/(float)Samples;
                float distance = t*(6*run+5*arc);
                int row = Mathf.Min(5,(int)(distance/(run+arc)));
                float s = distance-row*(run+arc);
                float sign = row%2==0 ? 1 : -1;
                float angle = Mathf.Max(0,s-run)/bend;
                float x = sign*(Mathf.Min(run,s)-run*.5f+bend*Mathf.Sin(angle));
                float y = rect.yMax-36-bend*(row*2+1-Mathf.Cos(angle));
                path[i] = new Vector2(rect.center.x+x+7*Mathf.Sin(17*t), y+5*Mathf.Sin(27*t+.6f));
            }
            for (int i=0;i<=Samples;i++)
                axes[i] = Vector2.Perpendicular(path[Mathf.Min(i+1,Samples)]-path[Mathf.Max(i-1,0)]).normalized;
        }

        private void Strip(VertexHelper vh, Vector2 point, Color tint, int width, bool connect)
        {
            int k = vh.currentVertCount;
            vh.AddVert(point, tint * color, Vector2.zero);
            if (!connect) return;
            vh.AddTriangle(k-width-1,k-width,k);
            vh.AddTriangle(k-width-1,k,k-1);
        }

        private void Arc(VertexHelper vh,Vector2 p,float radius,float angle,float sweep,float thickness,Color tint)
        {
            for(int i=0;i<=24;i++)
            {
                float a = angle+sweep*i/24;
                Vector2 n = new(Mathf.Cos(a),Mathf.Sin(a));
                Strip(vh,p+n*radius,tint,2,false);
                Strip(vh,p+n*(radius+thickness*Mathf.Sin(i*Mathf.PI/24)),tint,2,i!=0);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = GetPixelAdjustedRect();
            if (rect.width<1 || rect.height<1) return;
            Layout(rect);
            float time=Time.unscaledTime;
            float beat = Mathf.Pow(.5f+.5f*Mathf.Sin(time*(4+7*Alarm)),3);
            float wave=1-state.WaveTicks/(float)Bowel.WaveDuration;
            float scale=Mathf.Min(1,Mathf.Min(rect.width/176,rect.height/400));
            Color wall=Color.Lerp(Rose,AlarmColor,Alarm*(.34f+.4f*beat));
            for(int i=0;i<=Samples;i++)
            {
                float t=i/(float)Samples;
                float fullness=0;
                for(int j=-3;j<=3;j++)
                    if(state.Occupied(Mathf.Clamp(i+j,0,Samples-1)/4)) fullness+=(4-Mathf.Abs(j))/16f;
                float groove = Mathf.Pow(.5f+.5f*Mathf.Cos(t*153+Mathf.Sin(t*38)),5);
                float squeeze=state.Contracting ? Mathf.Max(0,1-Mathf.Abs(t-wave)*10) : 0;
                float ripple=Kind==StoolKind.Loose ? Mathf.Sin(time*6-t*55)*fullness : 0;
                radii[i]=scale*(17+9*fullness-2.1f*groove-6*squeeze+ripple+Alarm*beat*(1+3*t));
            }

            for(int i=0;i<=Samples;i++)
            {
                var n=axes[i];
                float r=radii[i]+3*scale;
                Vector2 p=path[i]+Vector2.down*3*scale;
                Strip(vh,p-r*n,new Color(.09f,.025f,.04f,.6f),2,false);
                Strip(vh,p+r*n,new Color(.09f,.025f,.04f,.6f),2,i>0);
            }
            // A shaded clay tube with a recessed, pigmented centre. Interpolate the
            // bulge, but keep each cell's pigment separate so one-cell gaps survive.
            for(int i=0;i<=Samples;i++)
            {
                float t=i/(float)Samples;
                var n=axes[i];
                float r=radii[i];
                float fold=Mathf.Pow(.5f+.5f*Mathf.Cos(t*153+Mathf.Sin(t*38)),5);
                float mark=state.Contracting? Mathf.Clamp01(1-Mathf.Abs(t-wave)*20):0;
                float fill=state.Occupied(Mathf.Min(i,Samples-1)/4)?1:0;
                if (i%4==0 && i>0 && i<Samples) fill=(fill+(state.Occupied(i/4-1)?1:0))*.5f;
                for(int j=0;j<=Sides;j++)
                {
                    float u=j*2f/Sides-1;
                    float z=Mathf.Sqrt(1-u*u);
                    float lighting=Mathf.Clamp01(.14f+.75f*z+u*Vector2.Dot(n,new Vector2(-.4f,.52f))-.21f*fold);
                    var clay=Color.Lerp(wall,Color.Lerp(Rim,identity,.55f),fill*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.69f,.29f,Mathf.Abs(u))));
                    var shade=Color.Lerp(Rim,clay,lighting);
                    shade=Color.Lerp(shade,new Color(1,.9f,.73f),Mathf.Pow(lighting,8)*.42f+mark*.32f);
                    if (j==0 || j==Sides) shade=Rim;
                    Strip(vh,path[i]+n*(u*r),shade,Sides+1,i>0 && j>0);
                }
            }
            for(int i=0;i<=Samples;i+=Samples)
            {
                var n=axes[i];
                float angle=Mathf.Atan2(n.y,n.x)+(i==0?0:Mathf.PI);
                for(int j=0;j<16;j++)
                {
                    int k=vh.currentVertCount;
                    Strip(vh,path[i],wall,0,false);
                    for(int l=0;l<2;l++)
                    {
                        float a=angle+(j+l)*Mathf.PI/16;
                        Strip(vh,path[i]+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radii[i],Rim,0,false);
                    }
                    vh.AddTriangle(k,k+1,k+2);
                }
            }
            if (state.Contracting)
            {
                int i=Mathf.Clamp(Mathf.RoundToInt(wave*Samples),0,Samples);
                float a=Mathf.Atan2(axes[i].y,axes[i].x);
                for(int side=0;side<2;side++)
                for(int band=0;band<2;band++)
                    Arc(vh,path[i],radii[i]+(6+band*9)*scale,a+side*Mathf.PI-.83f,1.66f,(5-band*2)*scale,band==0?Color.white:Honey);
            }
            if (Alarm>.01f)
            {
                var tint=Color.Lerp(Honey,AlarmColor,Alarm);
                tint.a=Alarm*(1-beat*.45f);
                Arc(vh,path[Samples],radii[Samples]+5+beat*10,Mathf.PI*.05f,Mathf.PI*1.9f,5*Alarm,tint);
                for (int j=-1;j<=1;j++)
                {
                    var direction = new Vector2(-1,j*.59f).normalized;
                    var across = Vector2.Perpendicular(direction)*3*scale;
                    var origin = path[Samples]+direction*(radii[Samples]+(15+beat*9)*scale);
                    int start = vh.currentVertCount;
                    Strip(vh,origin-across,tint,0,false);
                    Strip(vh,origin+across,tint,0,false);
                    Strip(vh,origin+direction*((19-5*Mathf.Abs(j))*scale*Alarm),tint,0,false);
                    vh.AddTriangle(start,start+1,start+2);
                }
            }
        }
    }
}
