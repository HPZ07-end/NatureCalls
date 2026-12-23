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
        /// <summary>0 to 1: about to burst (the Palace bell's warning).</summary>
        public float Boil { get; set; }

        public static readonly Color AlarmColor = new(1f,.35f,.22f);
        private static readonly Color Rose = new(1f,.78f,.86f);
        private static readonly Color Full = new(.88f,.43f,.49f);
        private static readonly Color Rim = new(.63f,.235f,.41f);
        private static readonly Color Honey = new(1f,.79f,.45f);
        private const int Samples = Bowel.Capacity * 4;
        private const int Sides = 16;
        private readonly Vector2[] path = new Vector2[Samples+1];
        private readonly Vector2[] axes = new Vector2[Samples+1];
        private readonly float[] radii = new float[Samples+1];
        private Vector2 dimensions;
        private void Update()
        {
            if (Boil > 0 || state.Contracting || Alarm > 0 || Kind == StoolKind.Loose && Fill > 0) SetVerticesDirty();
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

        // Tuck both ends into a soft stack. Sample the folds by arc length so
        // a bend and a straight section give the same space to one cell.
        private static readonly Vector2[] knots =
        {
            new(-17,103), new(-16,61), new(69,112), new(65,52),
            new(61,10), new(-76,91), new(-72,26),
            new(-69,-26), new(81,50), new(74,-15),
            new(68,-71), new(-64,4), new(-60,-55),
            new(-57,-99), new(16,-37), new(14,-98)
        };
        private readonly Vector2[] curve = new Vector2[161];
        private readonly float[] length = new float[161];
        private void Layout(Rect rect)
        {
            if (dimensions == rect.size) return;
            dimensions = rect.size;
            for (int i=0; i<curve.Length; i++)
            {
                int segment = Mathf.Min(i/32,4);
                int k = segment*3;
                float t = (i-segment*32)/32f, u = 1-t;
                var p = u*u*u*knots[k] + 3*u*u*t*knots[k+1] + 3*u*t*t*knots[k+2] + t*t*t*knots[k+3];
                curve[i] = rect.center + Vector2.Scale(p, new Vector2(rect.width/214,rect.height/276));
                if (i>0) length[i] = length[i-1] + Vector2.Distance(curve[i],curve[i-1]);
            }
            int end = 1;
            for (int i=0; i<=Samples; i++)
            {
                float distance = length[length.Length-1]*i/Samples;
                while (end<length.Length-1 && length[end]<distance) end++;
                path[i] = Vector2.Lerp(curve[end-1],curve[end],Mathf.InverseLerp(length[end-1],length[end],distance));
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

        private static Color Shade(Vector2 offset, Color clay, float mark)
        {
            float z = Mathf.Sqrt(Mathf.Max(0,1-offset.sqrMagnitude));
            float lighting = Mathf.Clamp01(.24f+.74f*z+Vector2.Dot(offset,new Vector2(-.18f,.28f)));
            return Color.Lerp(Color.Lerp(Rim,clay,lighting),new Color(1,.97f,1),Mathf.Pow(lighting,12)*.27f+mark*.32f);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = GetPixelAdjustedRect();
            if (rect.width<1 || rect.height<1) return;
            Layout(rect);
            float time=Time.unscaledTime;
            float alarm=Mathf.Max(Alarm,Boil);
            float beat = Mathf.Pow(.5f+.5f*Mathf.Sin(time*(4+7*alarm)),3);
            float wave=1-state.WaveTicks/(float)Bowel.WaveDuration;
            float scale=Mathf.Min(1,Mathf.Min(rect.width/214,rect.height/276));
            Color wall=Color.Lerp(Rose,new Color(1,.54f,.69f),alarm*beat*.32f);
            for(int i=0;i<=Samples;i++)
            {
                float t=i/(float)Samples;
                float fullness=0;
                for(int j=-3;j<=3;j++)
                    if(state.Occupied(Mathf.Clamp(i+j,0,Samples-1)/4)) fullness+=(4-Mathf.Abs(j))/16f;
                float squeeze=state.Contracting ? Mathf.Max(0,1-Mathf.Abs(t-wave)*10) : 0;
                float ripple=Kind==StoolKind.Loose ? Mathf.Sin(time*6-t*55)*fullness : 0;
                radii[i]=scale*(22+6*fullness-4*squeeze+ripple+alarm*beat*(1+t)+Boil*5*Mathf.Sin(time*27-t*64));
            }

            for(int i=0;i<=Samples;i++)
            {
                var n=axes[i];
                float r=radii[i]+3*scale;
                Vector2 p=path[i]+Vector2.down*3*scale;
                Strip(vh,p-r*n,new Color(.32f,.10f,.22f,.45f),2,false);
                Strip(vh,p+r*n,new Color(.32f,.10f,.22f,.45f),2,i>0);
            }
            // Smooth opaque pink clay. Interpolate the
            // bulge, but keep each cell's pigment separate so one-cell gaps survive.
            for(int i=0;i<=Samples;i++)
            {
                float t=i/(float)Samples;
                var n=axes[i];
                float r=radii[i];
                float mark=state.Contracting? Mathf.Clamp01(1-Mathf.Abs(t-wave)*20):0;
                float fill=state.Occupied(Mathf.Min(i,Samples-1)/4)?1:0;
                if (i%4==0 && i>0 && i<Samples) fill=(fill+(state.Occupied(i/4-1)?1:0))*.5f;
                var clay = Color.Lerp(wall,Full,fill);
                for(int j=0;j<=Sides;j++)
                {
                    var offset = n*(j*2f/Sides-1);
                    var shade = j==0 || j==Sides ? Rim : Shade(offset,clay,mark);
                    Strip(vh,path[i]+offset*r,shade,Sides+1,i>0 && j>0);
                }
            }
            for (int i=0;i<=Samples;i+=Samples)
            {
                var n = axes[i];
                float r = radii[i];
                float mark = state.Contracting ? Mathf.Clamp01(1-Mathf.Abs(i/(float)Samples-wave)*20) : 0;
                var clay = state.Occupied(i==0 ? 0 : Bowel.Capacity-1) ? Full : wall;
                // Continue the same light over both domes, sharing the diameter profile.
                var tangent = Vector2.Perpendicular(n)*(i==0 ? 1 : -1);
                for (int arc=0;arc<=Sides;arc++)
                {
                    float angle = Mathf.PI*arc/Sides;
                    var direction = n*Mathf.Cos(angle)+tangent*Mathf.Sin(angle);
                    for (int ring=0;ring<=Sides/2;ring++)
                    {
                        var offset = direction*(ring*2f/Sides);
                        var shade = ring==Sides/2 ? Rim : Shade(offset,clay,mark);
                        Strip(vh,path[i]+offset*r,shade,Sides/2+1,arc>0 && ring>0);
                    }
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
