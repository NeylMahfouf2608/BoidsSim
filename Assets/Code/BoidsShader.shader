Shader "Custom/BoidsURP"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.0, 0.4, 0.8, 1)
        _SpeedColor ("Max Speed Color", Color) = (1.0, 0.2, 0.0, 1)
        _FresnelColor ("Fresnel Color", Color) = (0.0, 1.0, 0.8, 1)
        _DeformAmount ("Deformation Amount", Range(0.0, 0.5)) = 0.05
        
        _SSSColor ("Translucency Color", Color) = (1.0, 0.8, 0.2, 1) 
        _SSSPower ("Translucency Focus", Range(1.0, 20.0)) = 5.0
        _AudioPulse ("Audio Pulse", Float) = 0.0
    }
    
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

        struct BoidData
        {
            float3 position;
            float3 velocity;
            int species;
        };

        StructuredBuffer<BoidData> _BoidsBuffer;

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _SpeedColor;
            half4 _FresnelColor;
            float _DeformAmount;
            half4 _SSSColor;
            float _SSSPower;
            float _AudioPulse;
        CBUFFER_END

        float4x4 CreateMatrix(float3 pos, float3 dir)
        {
            float3 forward = length(dir) > 0.001 ? normalize(dir) : float3(0, 0, 1);
            float3 up = float3(0, 1, 0);
            
            if (abs(dot(forward, up)) > 0.99) up = float3(0, 0, 1);
            
            float3 right = normalize(cross(up, forward));
            up = normalize(cross(forward, right));

            return float4x4(
                right.x, up.x, forward.x, pos.x,
                right.y, up.y, forward.y, pos.y,
                right.z, up.z, forward.z, pos.z,
                0, 0, 0, 1
            );
        }

        float RandomFromID(uint id)
        {
            return frac(sin(dot(float2(id, id * 1.618), float2(12.9898, 78.233))) * 43758.5453);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                uint instanceID     : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 normalWS     : TEXCOORD0;
                float3 positionWS   : TEXCOORD1; 
                float speed         : TEXCOORD2;
                uint instanceID     : TEXCOORD3;
                int species         : TEXCOORD4;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                BoidData data = _BoidsBuffer[IN.instanceID];
                float speed = length(data.velocity);
                
                float baseFreq = 15.0;       
                float speedFreqMult = 2.0;   
                float waveLength = 4.0;      
                float maxAmplitude = 0.6;    
                
                float randomOffset = RandomFromID(IN.instanceID) * 6.2831; 
                float phase = _Time.y * (baseFreq + speed * speedFreqMult) + randomOffset;
                float travelingWave = sin(phase - IN.positionOS.z * waveLength);
                float tailMask = smoothstep(0.1, -1.0, IN.positionOS.z); 
                
                float3 animPos = IN.positionOS.xyz;
                animPos.x += travelingWave * maxAmplitude * tailMask * saturate(speed);

                float stretch = 1.0 + (speed * _DeformAmount);
                float squash = 1.0 / sqrt(stretch);
                
                float audioVolume = 1.0 + (_AudioPulse * 3.0); 
                
                float3 localScale = float3(squash, squash, stretch) * audioVolume;
                float3 scaledPos = animPos * localScale;

                float4x4 transform = CreateMatrix(data.position, data.velocity);
                float3 positionWS = mul(transform, float4(scaledPos, 1.0)).xyz;
                
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.positionWS = positionWS;
                
                float3x3 objectToWorldRot = float3x3(transform[0].xyz, transform[1].xyz, transform[2].xyz);
                OUT.normalWS = normalize(mul(objectToWorldRot, IN.normalOS));
                OUT.speed = speed; 
                OUT.instanceID = IN.instanceID;
                OUT.species = data.species;
                
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 speciesColor = _BaseColor.rgb;
                if (IN.species == 0) speciesColor = half3(0.0, 0.8, 1.0);
                else if (IN.species == 1) speciesColor = half3(1.0, 0.2, 0.2);
                else if (IN.species == 2) speciesColor = half3(0.4, 1.0, 0.0);
                else if (IN.species == 3) speciesColor = half3(1.0, 0.8, 0.0);
                
                Light mainLight = GetMainLight();
                float3 normalWS = normalize(IN.normalWS);
                float3 viewDir = normalize(GetCameraPositionWS() - IN.positionWS);

                half diffuse = saturate(dot(normalWS, mainLight.direction));
                half ambient = 0.15;
                float randomVal = RandomFromID(IN.instanceID);
                half3 albedo = lerp(speciesColor, speciesColor * 1.3, randomVal * 0.3);

                float speedFactor = saturate(IN.speed / 5.0); 
                float fresnelTerm = 1.0 - saturate(dot(viewDir, normalWS));
                fresnelTerm = pow(fresnelTerm, 3.0);
                half3 currentFresnelColor = lerp(_FresnelColor.rgb, _SpeedColor.rgb, speedFactor);
                half3 fresnelGlow = fresnelTerm * currentFresnelColor * (1.0 + speedFactor * 1.5);

                half subsurface = saturate(dot(viewDir, -mainLight.direction));
                subsurface = pow(subsurface, _SSSPower);
                half3 sssGlow = subsurface * _SSSColor.rgb * mainLight.color;

                half3 finalColor = (albedo * (diffuse + ambient)) + fresnelGlow + sssGlow;
                
                float blackOutFactor = saturate(_AudioPulse * 5.0);
                finalColor = lerp(finalColor, half3(0.0, 0.0, 0.0), blackOutFactor);

                return half4(finalColor, _BaseColor.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma target 4.5

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                uint instanceID     : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
            };

            Varyings vertShadow(Attributes IN)
            {
                Varyings OUT;
                BoidData data = _BoidsBuffer[IN.instanceID];
                float speed = length(data.velocity);
                
                float baseFreq = 15.0;       
                float speedFreqMult = 2.0;   
                float waveLength = 4.0;      
                float maxAmplitude = 0.6;    
                
                float randomOffset = RandomFromID(IN.instanceID) * 6.2831; 
                float phase = _Time.y * (baseFreq + speed * speedFreqMult) + randomOffset;
                float travelingWave = sin(phase - IN.positionOS.z * waveLength);
                float tailMask = smoothstep(0.1, -1.0, IN.positionOS.z); 
                
                float3 animPos = IN.positionOS.xyz;
                animPos.x += travelingWave * maxAmplitude * tailMask * saturate(speed);

                float stretch = 1.0 + (speed * _DeformAmount);
                float squash = 1.0 / sqrt(stretch);
                
                float audioVolume = 1.0 + (_AudioPulse * 3.0); 
                
                float3 localScale = float3(squash, squash, stretch) * audioVolume;
                float3 scaledPos = animPos * localScale;

                float4x4 transform = CreateMatrix(data.position, data.velocity);
                float3 positionWS = mul(transform, float4(scaledPos, 1.0)).xyz;
                
                float3x3 objectToWorldRot = float3x3(transform[0].xyz, transform[1].xyz, transform[2].xyz);
                float3 normalWS = normalize(mul(objectToWorldRot, IN.normalOS));

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif

                OUT.positionCS = positionCS;
                return OUT;
            }

            half4 fragShadow(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}