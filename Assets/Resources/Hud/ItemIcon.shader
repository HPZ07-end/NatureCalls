// Draws an item's own meshes into its HUD icon, then gives the silhouette a pale sticker edge.
// Fixed key light on purpose: an icon must look the same in a dark cellar and under a chandelier.
Shader "Hidden/NatureCalls/ItemIcon"
{
    Properties
    {
        _MainTex ("Unedged icon", 2D) = "black" {}
        _IconMap ("Item texture", 2D) = "white" {}
        _IconColor ("Item colour", Color) = (1,1,1,1)
    }
    SubShader
    {
        Pass
        {
            Name "Model"
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _IconMap;
            float4 _IconMap_ST, _IconColor;

            struct Data { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float2 uv : TEXCOORD1; };

            Data Vert(float4 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Data data;
                data.position = UnityObjectToClipPos(position);
                data.normal = UnityObjectToWorldNormal(normal);
                data.uv = uv * _IconMap_ST.xy + _IconMap_ST.zw;
                return data;
            }

            float4 Frag(Data data) : SV_Target
            {
                float light = dot(normalize(data.normal), normalize(float3(-.45, .75, -.5)));
                float3 color = tex2D(_IconMap, data.uv).rgb * _IconColor.rgb;
                // Dark metals and woods would vanish at 60 px, so lift the floor a little.
                return float4(saturate(color * (.82 + .5 * light) + .05), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Sticker"
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            float4 Frag(v2f_img data) : SV_Target
            {
                float4 item = tex2D(_MainTex, data.uv);
                float edge = 0;
                for (int i = 0; i < 20; i++)
                {
                    float2 way;
                    sincos(i * (6.2831853 / 20), way.y, way.x);
                    edge = max(edge, tex2D(_MainTex, data.uv + way * _MainTex_TexelSize.xy * 5).a);
                }
                // item is premultiplied by its own coverage after the multisample resolve.
                return float4(item.rgb + float3(1, .953, .851) * (1 - item.a), max(item.a, edge));
            }
            ENDHLSL
        }
    }
}
