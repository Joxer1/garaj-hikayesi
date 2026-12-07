Shader "Garaj/Showroom Glass"
{
    Properties { _Color ("Glass Tint", Color) = (0.74,0.82,0.80,0.055) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Back
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; half rim : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                float3 toEye=WorldSpaceViewDir(v.vertex);
                float grazing=1.0-abs(dot(normalize(toEye),UnityObjectToWorldNormal(v.normal)));
                o.rim=grazing*grazing*grazing;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                return fixed4(_Color.rgb,saturate(_Color.a+i.rim*.10h));
            }
            ENDCG
        }
    }
    Fallback Off
}
