Shader "Custom/OceanProcedural"
{
    // 从 ComputeBuffer 直接读取顶点/法线，无 CPU 读回，用于 GPU 直绘（DrawProcedural）
    Properties
    {
        _MainTex ("Water Texture", 2D) = "white" {}
        _LightPosition ("Light Position", Vector) = (0, 10, 0, 1)
        _FogDistance ("Fog Distance", Float) = 500.0
        _FogColor ("Fog Color", Color) = (0.25, 0.75, 0.65, 1.0)
        _EmissiveContribution ("Emissive Contribution", Range(0, 1)) = 0.0
        _AmbientContribution ("Ambient Contribution", Range(0, 1)) = 0.3
        _DiffuseContribution ("Diffuse Contribution", Range(0, 1)) = 0.3
        _SpecularContribution ("Specular Contribution", Range(0, 3)) = 1.8
        _Shininess ("Shininess", Range(1, 200)) = 120.0
        _EmissiveColor ("Emissive Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _AmbientColor ("Ambient Color", Color) = (0.0, 0.65, 0.75, 1.0)
        _DiffuseColor ("Diffuse Color", Color) = (0.5, 0.65, 0.75, 1.0)
        _SpecularColor ("Specular Color", Color) = (1.0, 0.25, 0.0, 1.0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"

            StructuredBuffer<float3> _Vertices;
            StructuredBuffer<float3> _Normals;
            StructuredBuffer<int>    _Indices;

            float _Nplus1;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _LightPosition;
            float _FogDistance;
            float4 _FogColor;
            float _EmissiveContribution, _AmbientContribution, _DiffuseContribution, _SpecularContribution, _Shininess;
            float4 _EmissiveColor, _AmbientColor, _DiffuseColor, _SpecularColor;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal_vector : TEXCOORD0;
                float3 light_vector : TEXCOORD1;
                float3 halfway_vector : TEXCOORD2;
                float2 tex_coord : TEXCOORD3;
                float fog_factor : TEXCOORD4;
                float4 world_pos : TEXCOORD5;
            };

            v2f vert (uint id : SV_VertexID)
            {
                int idx = _Indices[id];
                float3 vertex = _Vertices[idx];
                float3 normal = _Normals[idx];

                float4 world_pos = mul(unity_ObjectToWorld, float4(vertex, 1.0));
                float4 view_pos = mul(UNITY_MATRIX_V, world_pos);
                float3 world_normal = normalize(mul((float3x3)unity_ObjectToWorld, normal));

                v2f o;
                o.pos = mul(UNITY_MATRIX_P, view_pos);
                o.world_pos = world_pos;
                o.fog_factor = min(-view_pos.z / _FogDistance, 1.0);
                o.normal_vector = mul((float3x3)UNITY_MATRIX_V, world_normal);
                float3 light_view_pos = mul(UNITY_MATRIX_V, float4(_LightPosition.xyz, 1.0)).xyz;
                o.light_vector = normalize(light_view_pos - view_pos.xyz);
                float3 view_dir = normalize(-view_pos.xyz);
                o.halfway_vector = normalize(o.light_vector + view_dir);
                // UV 由网格索引推导：idx = row*(N+1)+col
                float row = (float)(idx / (int)_Nplus1);
                float col = (float)(idx % (int)_Nplus1);
                o.tex_coord = float2(col / _Nplus1, row / _Nplus1);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 normal1 = normalize(i.normal_vector);
                float3 light_vector1 = normalize(i.light_vector);
                float3 halfway_vector1 = normalize(i.halfway_vector);
                fixed4 tex_color = tex2D(_MainTex, i.tex_coord);
                float NdotL = dot(normal1, light_vector1);
                bool facing = NdotL > 0.0;
                fixed4 emissive = _EmissiveColor * _EmissiveContribution;
                fixed4 ambient = _AmbientColor * _AmbientContribution * tex_color;
                fixed4 diffuse = _DiffuseColor * _DiffuseContribution * tex_color * max(NdotL, 0.0);
                fixed4 specular = fixed4(0,0,0,0);
                if (facing) {
                    float NdotH = max(dot(normal1, halfway_vector1), 0.0);
                    specular = _SpecularColor * _SpecularContribution * tex_color * pow(NdotH, _Shininess);
                }
                fixed4 lighting_color = emissive + ambient + diffuse + specular;
                fixed4 final_color = lighting_color * (1.0 - i.fog_factor) + _FogColor * i.fog_factor;
                final_color.a = 1.0;
                return final_color;
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
