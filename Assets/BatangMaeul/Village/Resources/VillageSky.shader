Shader "BatangMaeul/Village Sky"
{
    Properties { [PerRendererData] _MainTex ("Village", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off Lighting Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _SkyTop, _Horizon, _Pines, _Snow;
            float _Night;
            struct Vertex { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Vertex vert(appdata_base v)
            {
                Vertex o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }
            float4 frag(Vertex i) : SV_Target
            {
                float4 original = tex2D(_MainTex, i.uv);
                if (_Night >= 1) return original;
                float red = round(original.r * 255);
                // The source sky has eight 32-pixel bands. Stars take the colour of their band.
                float band = saturate(floor((1 - i.uv.y) * 10) / 7);
                float3 day = lerp(_SkyTop.rgb, _Horizon.rgb, band);
                if (red == 44 || (red > 54 && red < 240))
                    day = lerp(_Pines.rgb, _Snow.rgb, saturate((red - 44) / 136));
                return lerp(float4(day, 1), original, _Night);
            }
            ENDCG
        }
    }
}
