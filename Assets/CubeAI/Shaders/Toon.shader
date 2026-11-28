Shader "CubeAI/Toon" {
Properties {
  _Color ("Color", Color) = (1,1,1,1)
  _MainTex ("Albedo", 2D) = "white" {}
  _Emission ("Emission", Color) = (0,0,0,0)
}
SubShader {
  Tags { "RenderType"="Opaque" }
  LOD 200
  CGPROGRAM
  #pragma surface surf Toon fullforwardshadows
  #pragma target 3.0
  sampler2D _MainTex; fixed4 _Color; fixed4 _Emission;
  struct Input { float2 uv_MainTex; float4 color : COLOR; };
  half4 LightingToon (SurfaceOutput s, half3 lightDir, half atten) {
    half nl = dot(s.Normal, lightDir);
    half d = smoothstep(-0.03, 0.07, nl);
    half sh = smoothstep(0.30, 0.60, atten);
    half l = d * sh;
    half4 c;
    c.rgb = s.Albedo * _LightColor0.rgb * l * 0.8;
    c.a = s.Alpha;
    return c;
  }
  void surf (Input IN, inout SurfaceOutput o) {
    fixed4 t = tex2D(_MainTex, IN.uv_MainTex) * _Color * IN.color;
    o.Albedo = t.rgb;
    o.Emission = _Emission.rgb;
    o.Alpha = 1;
  }
  ENDCG
}
FallBack "Diffuse"
}
