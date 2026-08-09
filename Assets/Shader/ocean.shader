Shader "Custom/Ocean"
{
    Properties
    {
        _MainTex ("Water Texture", 2D) = "white" {}
        _LightPosition ("Light Position", Vector) = (0, 10, 0, 1)
        _FogDistance ("Fog Distance", Float) = 500.0
        _FogColor ("Fog Color", Color) = (0.25, 0.75, 0.65, 1.0)
        
        // 光照参数
        _EmissiveContribution ("Emissive Contribution", Range(0, 1)) = 0.0
        _AmbientContribution ("Ambient Contribution", Range(0, 1)) = 0.3
        _DiffuseContribution ("Diffuse Contribution", Range(0, 1)) = 0.3
        _SpecularContribution ("Specular Contribution", Range(0, 3)) = 1.8
        _Shininess ("Shininess", Range(1, 200)) = 120.0
        
        // 颜色参数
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
            #include "UnityCG.cginc"
            
            // 属性变量
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _LightPosition;
            float _FogDistance;
            float4 _FogColor;
            
            float _EmissiveContribution;
            float _AmbientContribution;
            float _DiffuseContribution;
            float _SpecularContribution;
            float _Shininess;
            
            float4 _EmissiveColor;
            float4 _AmbientColor;
            float4 _DiffuseColor;
            float4 _SpecularColor;
            
            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };
            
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
            
            v2f vert (appdata v)
            {
                v2f o;
                
                // 世界坐标变换
                float4 world_pos = mul(unity_ObjectToWorld, v.vertex);
                float4 view_pos = mul(UNITY_MATRIX_V, world_pos);
                o.pos = mul(UNITY_MATRIX_P, view_pos);
                o.world_pos = world_pos;
                
                // 雾化因子计算
                o.fog_factor = min(-view_pos.z / _FogDistance, 1.0);
                
                // 法线变换到世界空间
                float3 world_normal = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                o.normal_vector = mul((float3x3)UNITY_MATRIX_V, world_normal);
                
                // 光照向量计算
                float3 light_world_pos = _LightPosition.xyz;
                float3 light_view_pos = mul(UNITY_MATRIX_V, float4(light_world_pos, 1.0)).xyz;
                o.light_vector = normalize(light_view_pos - view_pos.xyz);
                
                // 半程向量计算
                float3 view_dir = normalize(-view_pos.xyz);
                o.halfway_vector = normalize(o.light_vector + view_dir);
                
                // 纹理坐标
                o.tex_coord = TRANSFORM_TEX(v.uv, _MainTex);
                
                return o;
            }
            
            fixed4 frag (v2f i) : SV_Target
            {
                // 归一化插值向量
                float3 normal1 = normalize(i.normal_vector);
                float3 light_vector1 = normalize(i.light_vector);
                float3 halfway_vector1 = normalize(i.halfway_vector);
                
                // 纹理采样
                fixed4 tex_color = tex2D(_MainTex, i.tex_coord);
                
                // 光照计算
                float NdotL = dot(normal1, light_vector1);
                bool facing = NdotL > 0.0;
                
                // Phong光照模型
                fixed4 emissive = _EmissiveColor * _EmissiveContribution;
                fixed4 ambient = _AmbientColor * _AmbientContribution * tex_color;
                fixed4 diffuse = _DiffuseColor * _DiffuseContribution * tex_color * max(NdotL, 0.0);
                
                fixed4 specular = fixed4(0, 0, 0, 0);
                if (facing) {
                    float NdotH = max(dot(normal1, halfway_vector1), 0.0);
                    specular = _SpecularColor * _SpecularContribution * tex_color * pow(NdotH, _Shininess);
                }
                
                // 最终光照颜色
                fixed4 lighting_color = emissive + ambient + diffuse + specular;
                
                // 应用雾化效果
                fixed4 final_color = lighting_color * (1.0 - i.fog_factor) + _FogColor * i.fog_factor;
                
                final_color.a = 1.0;
                return final_color;
            }
            ENDCG
        }
    }
    
    FallBack "Diffuse"
} 