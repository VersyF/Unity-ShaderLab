
Shader "Furina/Test_VertexColor"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)

        [Enum(RGBA, 0, R, 1, G, 2, B, 3, A, 4)]
        _Channel ("Display Channel", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardUnlit"

            Tags
            {
                "LightMode" = "UniversalForward"
            }

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Channel;
            CBUFFER_END

            // 顶点输入
            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
            };

            // 顶点输出
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
            };

            // 顶点着色器
            Varyings vert(Attributes input)
            {
                Varyings output;

                output.positionCS =
                    TransformObjectToHClip(input.positionOS.xyz);

                output.color = input.color;

                return output;
            }

            // 片元着色器
            half4 frag(Varyings input) : SV_Target
            {
                half4 color = input.color * _BaseColor;

                // 通道选择
                half channelValue = 0;

                if (_Channel < 0.5)
                {
                    // RGBA：显示完整颜色
                    return color;
                }
                else if (_Channel < 1.5)
                {
                    // R
                    channelValue = color.r;
                }
                else if (_Channel < 2.5)
                {
                    // G
                    channelValue = color.g;
                }
                else if (_Channel < 3.5)
                {
                    // B
                    channelValue = color.b;
                }
                else
                {
                    // A
                    channelValue = color.a;
                }

                // 单通道以灰度形式显示
                return half4(
                    channelValue,
                    channelValue,
                    channelValue,
                    1.0
                );
            }

            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
