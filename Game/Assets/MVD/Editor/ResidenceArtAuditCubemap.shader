Shader "Hidden/ResidenceArtAudit/CubemapPreview"
{
    Properties { _AuditCube("Cube", Cube) = "" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            samplerCUBE _AuditCube;

            float4 frag(v2f_img input) : SV_Target
            {
                float longitude = (input.uv.x * 2.0 - 1.0) * UNITY_PI;
                float latitude = (input.uv.y - 0.5) * UNITY_PI;
                float horizontal = cos(latitude);
                float3 direction = float3(horizontal * sin(longitude), sin(latitude), horizontal * cos(longitude));
                return float4(texCUBE(_AuditCube, direction).rgb, 1.0);
            }
            ENDCG
        }
    }
}
