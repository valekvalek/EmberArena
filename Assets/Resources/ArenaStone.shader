Shader "Ember Arena/Stone"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Glow ("Glow", Float) = 0.18
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert addshadow
        fixed4 _Color;
        half _Glow;
        struct Input
        {
            float3 worldPos;
        };
        void surf(Input input, inout SurfaceOutput output)
        {
            output.Albedo = _Color.rgb;
            output.Emission = _Color.rgb * _Glow;
            output.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
