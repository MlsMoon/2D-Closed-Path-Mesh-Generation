Shader /*ase_name*/ "LyShader/MetroTD/DomainEffect" /*end*/
{
    Properties
    {
        [Header(DrawLine)]
        [Space(10)]
        _DrawLineTex("DrawLineTex", 2D) = "black" {}
        _DrawLineColor("DrawLineColor", Color) = (1,1,1,1)
        _DrawLineTilling("Tilling", Range(0, 100)) = 1

        [Space(20)]
        [Header(Properties)]
        [Space(10)]
        _BiggerBorderHardEdge("大渐变硬边效果", Range(0, 1)) = 0.5
        _SmallerBorderHardEdge("小渐变硬边效果", Range(0, 1)) = 0.5

        [Space(10)]
        _GradientWidthBigger("大渐变宽度", Range(0, 5)) = 1.5
        _GradientWidthSmaller("小渐变宽度", Range(0, 4)) = 1.5

        [Space(10)]
        _BorderColorBigger("大渐变颜色", Color) = (1,1,1,1)
        _BorderColorSmaller("小渐变颜色", Color) = (1,1,1,1)

        [Space(10)]
        _OffsetIntensityBigger("大渐变偏移强度", Range(0, 1.5)) = 1
        _OffsetIntensitySmaller("小渐变偏移强度", Range(0, 1.5)) = 1

        [Space(10)]
        _OffsetFrequency("偏移密度", Range(0, 1)) = 1

        [Space(10)]
        _RandomOffset("随机偏移", Range(0, 1)) = 1

        [Space(10)]
        _DisturbSpeed("扰动速度", Range(0, 10)) = 1

        [Space(10)]
        _GradientMaskPow("渐变遮罩强度", Range(0, 10)) = 1

        [Header(BrightColorAlpha)]
        [Space(10)]
        [Toggle(_USE_BRIGHT_COLOR)] _UseBrightColor("BrightColor", Float) = 0
        _AlphaOffset("AlphaOffset", Range(-1, 1)) = -0.2

        [Space(20)]
        [Header(Tex)]
        _BorderNoiseTex("BorderNoiser", 2D) = "white" {}

        [Header(FloatingShape)]
        _ShapeMaskTex("Shape Mask", 2D) = "white" {}
        _ShapeColor("Shape Color", Color) = (1,1,1,1)
        _FloatSpeed("Float Speed", Float) = 0.3
        _ShapeFrequency("Shape Frequency", Float) = 0.15
        _ShapeIntensity("Shape Intensity", Float) = 1.0


        /*ase_props*/
        [HideInInspector][NoScaleOffset] unity_Lightmaps("unity_Lightmaps", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] unity_LightmapsInd("unity_LightmapsInd", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] unity_ShadowMasks("unity_ShadowMasks", 2DArray) = "" {}
    }

    SubShader
    {
        /*ase_subshader_options:Name=Additional Options
            Option:Vertex Position:Absolute,Relative:Relative
                Absolute:SetDefine:ASE_ABSOLUTE_VERTEX_POS 1
                Absolute:SetPortName:Sprite Lit:4,Vertex Position
                Relative:RemoveDefine:ASE_ABSOLUTE_VERTEX_POS 1
                Relative:SetPortName:Sprite Lit:4,Vertex Offset
            Option:Debug Display:false,true:false
                true:SetDefine:pragma multi_compile _ DEBUG_DISPLAY
                false,disable:RemoveDefine:pragma multi_compile _ DEBUG_DISPLAY
            Option:External Alpha:false,true:false
                true:SetDefine:pragma multi_compile _ ETC1_EXTERNAL_ALPHA
                false,disable:RemoveDefine:pragma multi_compile _ ETC1_EXTERNAL_ALPHA
        */

        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+0"
            "UniversalMaterialType" = "Lit"
            "ShaderGraphShader"="true"
            "ShaderGraphTargetId"=""
        }

        Cull Off
        HLSLINCLUDE
        #pragma target 2.0
        #pragma prefer_hlslcc gles
        #pragma exclude_renderers d3d9 // ensure rendering platforms toggle list is visible

        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Filtering.hlsl"
        ENDHLSL

        /*ase_pass*/

        Pass
        {
            Name "Sprite Lit"
            Tags
            {
                "LightMode" = "UniversalForward"
                "RenderType" = "Transparent"
                "Queue" = "Transparent"
            }
            
            Stencil
            {
                Ref 11
                Comp Always
                Pass Replace   // 写入 11
            }

            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZTest LEqual
            ZWrite Off
            Offset 0,0
            ColorMask RGBA
            /*ase_stencil*/

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ USE_SHAPE_LIGHT_TYPE_0
            #pragma multi_compile _ USE_SHAPE_LIGHT_TYPE_1
            #pragma multi_compile _ USE_SHAPE_LIGHT_TYPE_2
            #pragma multi_compile _ USE_SHAPE_LIGHT_TYPE_3

            #define _SURFACE_TYPE_TRANSPARENT 1

            #define SHADERPASS SHADERPASS_SPRITELIT
            #define SHADERPASS_SPRITELIT

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ShaderGraphFunctions.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/LightingUtility.hlsl"

            #if USE_SHAPE_LIGHT_TYPE_0
            SHAPE_LIGHT (0)
            #endif

            #if USE_SHAPE_LIGHT_TYPE_1
            SHAPE_LIGHT (1)
            #endif

            #if USE_SHAPE_LIGHT_TYPE_2
            SHAPE_LIGHT (2)
            #endif

            #if USE_SHAPE_LIGHT_TYPE_3
            SHAPE_LIGHT (3)
            #endif

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/CombinedShapeLightShared.hlsl"

            /*ase_pragma*/

            /*ase_globals*/

            /*params*/
            StructuredBuffer<float4> _PolyBuffer;
            int _PolyCount;

            TEXTURE2D(_BorderNoiseTex);
            SAMPLER(sampler_BorderNoiseTex);

            // 渐变参数
            float _GradientWidthBigger; // 控制渐变宽度
            float _GradientWidthSmaller;
            half4 _BorderColorBigger;
            half4 _BorderColorSmaller;
            float _BiggerBorderHardEdge;
            float _SmallerBorderHardEdge;
            float _OffsetIntensityBigger;
            float _OffsetIntensitySmaller;
            float _OffsetFrequency;
            float _RandomOffset;
            float _DisturbSpeed;
            float _GradientMaskPow;

            float _AlphaOffset;
            float _UseBrightColor;

            //  绘制线参数
            half4 _DrawLineColor;
            float _DrawLineTilling;
            TEXTURE2D(_DrawLineTex);
            SAMPLER(sampler_DrawLineTex);

            // Shape参数
            TEXTURE2D(_ShapeMaskTex);
            SAMPLER(sampler_ShapeMaskTex);
            half4 _ShapeColor;
            float _FloatSpeed;
            float _ShapeFrequency;
            float _ShapeIntensity;
            /*end*/
            
            float2 RotateUV(float2 uv, float2 center, float angle)
            {
                float2 p = uv - center;
                
                float s = sin(angle);
                float c = cos(angle);

                float2 rotated;
                rotated.x = p.x * c - p.y * s;
                rotated.y = p.x * s + p.y * c;
                
                return rotated + center;
            }

            float hash21(float2 p)
            {
                float3 p3 = frac(float3(p.x, p.y, p.x) * 0.1031);
                p3 += dot(p3, p3.yzx + 31.32);
                return frac((p3.x + p3.y) * p3.z);
            }

            float getLuminance(float3 rgb)
            {
                return dot(rgb, float3(0.299, 0.587, 0.114));
            }

            float remap(float value, float a, float b, float c, float d)
            {
                return (value - a) / (b - a) * (d - c) + c;
            }

            float DistToSegment(float2 p, float2 a, float2 b)
            {
                float2 ab = b - a;
                float t = saturate(dot(p - a, ab) / dot(ab, ab));
                float2 proj = a + t * ab;
                return length(p - proj);
            }

            float ProjectT(float2 p, float2 a, float2 b)
            {
                float2 ab = b - a;
                float2 ap = p - a;
                float len2 = dot(ab, ab);
                if (len2 <= 1e-6) return 0.0; // 避免除0

                float t = dot(ap, ab) / len2;
                return saturate(t); // clamp to 0~1
            }

            struct VertexInput
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float4 uv0 : TEXCOORD0;
                float4 color : COLOR;
                /*ase_vdata:p=p;n=n;t=t;c=c;uv0=tc0*/
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VertexOutput
            {
                float4 clipPos : SV_POSITION;
                float4 texCoord0 : TEXCOORD0;
                float4 color : TEXCOORD1;
                float4 screenPosition : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                /*ase_interp(4,):sp=sp;uv0=tc0;*/
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            #if ETC1_EXTERNAL_ALPHA
            TEXTURE2D (_AlphaTex); SAMPLER (sampler_AlphaTex);
            float _EnableAlphaTexture;
            #endif

            /*ase_funcs*/

            VertexOutput vert(VertexInput v /*ase_vert_input*/)
            {
                VertexOutput o = (VertexOutput)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                /*ase_vert_code:v=VertexInput;o=VertexOutput*/
                #ifdef ASE_ABSOLUTE_VERTEX_POS
                float3 defaultVertexValue = v.vertex.xyz;
                #else
                float3 defaultVertexValue = float3(0, 0, 0);
                #endif
                float3 vertexValue = /*ase_vert_out:Vertex Offset;Float3;4;-1;_Vertex*/defaultVertexValue/*end*/;
                #ifdef ASE_ABSOLUTE_VERTEX_POS
                v.vertex.xyz = vertexValue;
                #else
                v.vertex.xyz += vertexValue;
                #endif
                v.normal = /*ase_vert_out:Vertex Normal;Float3;5;-1;_VNormal*/v.normal/*end*/;
                v.tangent.xyz = /*ase_vert_out:Vertex Tangent;Float3;6;-1;_VTangent*/v.tangent.xyz/*end*/;

                VertexPositionInputs vertexInput = GetVertexPositionInputs(v.vertex.xyz);


                o.texCoord0 = v.uv0;
                o.color = v.color;
                o.clipPos = vertexInput.positionCS;
                o.screenPosition = vertexInput.positionNDC;
                o.positionWS = vertexInput.positionWS;
                return o;
            }

            half4 frag(VertexOutput IN /*ase_frag_input*/) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                /*ase_local_var:wp*/
                float3 positionWS = IN.positionWS.xyz;


                float2 p = IN.positionWS.xy;

                float minDist = 999999.0;
                int minIndex = -1;

                [loop]
                for (int k = 0; k < _PolyCount; k++)
                {
                    float4 e = _PolyBuffer[k];
                    float2 a = e.xy;
                    float2 b = e.zw;

                    float dist = DistToSegment(p, a, b);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        minIndex = k;
                    }
                }

                float2 uv1 = (p + _RandomOffset * 50.2150) * 0.07 * _OffsetFrequency;
                float2 uv2 = (p + float2(1.54165, 5.5465) + _RandomOffset * 50.851) * 0.1 * _OffsetFrequency;
                float2 uv3 = (p + float2(-9.3561156, 4.8498586)) * 0.03;
                float2 uv4 = (p + float2(3.514656, -6.212355)) * 0.08;

                float2 uv_disturt = (p + float2(3.2, -6.9)) * 0.08 + _Time.x * 0.5 * _DisturbSpeed;
                float2 uv_disturt2 = (p + float2(-4.8, 5.1)) * 0.1 + _Time.x * 0.3 * _DisturbSpeed;
                float disturt = SAMPLE_TEXTURE2D(_BorderNoiseTex, sampler_BorderNoiseTex, uv_disturt).r;
                float disturt2 = SAMPLE_TEXTURE2D(_BorderNoiseTex, sampler_BorderNoiseTex, uv_disturt2).r;
                disturt = saturate(pow(disturt, 0.5));

                // return float4(disturt, disturt, disturt, 1);

                float offset1 = SAMPLE_TEXTURE2D(_BorderNoiseTex, sampler_BorderNoiseTex, uv1).r
                    * 0.3 * _OffsetIntensityBigger;
                float offset2 = SAMPLE_TEXTURE2D(_BorderNoiseTex, sampler_BorderNoiseTex, uv2).r
                    * 0.5 * _OffsetIntensitySmaller;
                float randomMask1 = SAMPLE_TEXTURE2D(_BorderNoiseTex, sampler_BorderNoiseTex, uv3).r
                    * 0.3 + (1.0 - _BiggerBorderHardEdge) * disturt;
                float randomMask2 = SAMPLE_TEXTURE2D(_BorderNoiseTex, sampler_BorderNoiseTex, uv4).r
                    * 0.3 + +(1.0 - _SmallerBorderHardEdge) * disturt2;


                randomMask1 = saturate(randomMask1);
                randomMask2 = saturate(randomMask2);

                // return float4(offset, offset, offset, 1);
                // 渐变（向内衰减）
                float t1_origin = 1.0 - saturate(minDist / _GradientWidthBigger);
                float t2_origin = 1.0 - saturate(minDist / _GradientWidthSmaller);
                float t1 = 1.0 - saturate(minDist / _GradientWidthBigger + offset1 * disturt);
                float t2 = 1.0 - saturate(minDist / _GradientWidthSmaller + offset2 * disturt2);


                t1 = lerp(step(0.15, t1), t1, randomMask1);
                t2 = lerp(step(0.1, t2), t2, randomMask2);


                t1 = saturate(pow(t1, 1.5));
                t2 = saturate(lerp(0.0, 1.0, t2));

                float graidentMask = remap(t1_origin, 0., 1., 0.0, 1.0);
                float graidentMaskPowered = pow(graidentMask, _GradientMaskPow);

                // return float4(graidentMask, graidentMask, graidentMask, 1);

                float4 col = lerp(float4(0, 0, 0, 0), _BorderColorBigger.rgba, t1);
                float4 savedColor = col;

                float4 col2 = lerp(float4(0, 0, 0, 0), _BorderColorSmaller.rgba, t2);
                col = col + col2;

                if (_UseBrightColor)
                {
                    col.a = ((getLuminance(col.rgb) + _AlphaOffset) * 1.3);
                }
                col.a *= graidentMaskPowered;
                // col.a = remap(col.a, 0.0, 1.0, -0.1, 1.0);
                
                // 获取最近的 edge
                float4 eMin = _PolyBuffer[minIndex];
                float2 aMin = eMin.xy;
                float2 bMin = eMin.zw;
                float distance_ab = distance(aMin, bMin);
                
                // 计算投影参数 t
                float origin_t = ProjectT(p, aMin, bMin) * distance_ab;
                float t = origin_t / _DrawLineTilling;
                
                // Floating Shape效果
                // if (distance_ab > 5.0)
                // {
                //     // 构造uv
                //     float uv_floating_y = minDist / 2.0;
                //     float random1 = hash21(float2(aMin.x, bMin.y)) + 0.5;
                //     uv_floating_y -= _Time.x * 10.5 * random1 + random1 * 10;
                //     // min_threshold = 0.0;
                //     // max_threshold = 1;
                //     // uv_floating_y = smoothstep(min_threshold, max_threshold, uv_floating_y);
                //     uv_floating_y = abs(fmod(uv_floating_y, 5.));
                //     uv_floating_y = smoothstep(3.5, 5.0, uv_floating_y);
                //     // return float4(uv_floating_y, uv_floating_y, uv_floating_y, 1);
                //
                //     float t_temp = origin_t;
                //
                //     // 限制t 只有在中点附近的t有效
                //     // t -= (distance_ab + (hash21(float2(aMin.x, bMin.y)) - 0.5) * 10) * 0.5;
                //     t_temp -= (distance_ab) * 0.5;
                //     t_temp *= 0.4; // scale
                //     t_temp = smoothstep(0.0, 1.0, t_temp);
                //     float2 uv_floating = float2(t_temp, uv_floating_y);
                //     // uv_floating = RotateUV(uv_floating, float2(0.5,0.5) ,_Time.x * 10.5);
                //
                //     // return float4(uv_floating.x, uv_floating.y, 0, 1);
                //
                //     float s = SAMPLE_TEXTURE2D(_ShapeMaskTex, sampler_ShapeMaskTex, uv_floating).r;
                //     graidentMask = 1.0 - saturate(minDist / (_GradientWidthBigger + 2));
                //     graidentMask = pow(graidentMask, 5.5);
                //
                //     // return float4(graidentMask, graidentMask, graidentMask, 1);
                //
                //     float3 shape_color = _BorderColorBigger.rgb *1.3;
                //     float shape_alpha = col.a;
                //     float4 shape_color_final = float4(shape_color, shape_alpha);
                //     col = lerp(col, shape_color_final, s);
                //     
                //     return float4(s, s, s, 1);
                // }
                
                /*手绘线边框效果*/
                // 构造uv
                float uv_y = saturate(minDist / (3.0 + disturt * 0.6));

                float min_threshold = 0.0;
                float max_threshold = 1.0;
                uv_y = smoothstep(min_threshold, max_threshold, uv_y);
                // float mask = step(0.51, uv_y);
                // uv_y = edgeNorm * mask;
                // uv_y = step(uv_y , 0.9);
                
                float2 uv_drawLine = float2(t, uv_y);
                float col_drawLine = SAMPLE_TEXTURE2D(_DrawLineTex, sampler_DrawLineTex, uv_drawLine).r;

                col = lerp(col, _DrawLineColor, col_drawLine);

                // col.rgb += s*_BorderColorBigger.rgb;


                // float2 test_dir  = float2(1,0);
                // float2 localP = p - originCenter + float2(0.5, 0.5);
                // float2 moved_p = localP + originCenter + shape_move_dir * shape_float_time* shapemask;

                // float tile_slice = 6;
                // float uv_slice = 2;
                // float2 scaledP = p / tile_slice;
                // // return float4(scaledP.x, scaledP.y, 0, 1);
                //
                // float2 uvShape =  frac(scaledP);
                // // return float4(uvShape.x,uvShape.y,0,1);
                //
                // float2 originCenter = floor(scaledP) * tile_slice;
                //
                // int new_minIndex = -1;
                // minDist = 999999.0;
                // [loop]
                // for (int k = 0; k < _PolyCount; k++)
                // {
                //     float4 e = _PolyBuffer[k];
                //     float2 a = e.xy;
                //     float2 b = e.zw;
                //
                //     float dist = DistToSegment(originCenter, a, b);
                //     if (dist < minDist)
                //     {
                //         minDist = dist;
                //         new_minIndex = k;
                //     }
                // }
                //
                // // return float4(abs( originCenter.x), abs(originCenter.y), 0, 1);
                //
                // float shapemask = step(hash21(floor(scaledP)), 0.6);
                // // return float4(shapemask, shapemask, shapemask, 1);
                //
                // aMin = _PolyBuffer[new_minIndex].xy;
                // bMin = _PolyBuffer[new_minIndex].zw;
                // float2 nearestEdgeCenter = (aMin + bMin) / 2 ;
                // float2 shape_move_dir =  normalize(originCenter  - nearestEdgeCenter);
                //
                // // return float4(shape_move_dir.x, shape_move_dir.y, 0, 1);
                //
                // float2 test_move_dir = float2(1,0);
                //
                // uvShape = frac( uvShape - shape_move_dir /2 * _Time.x*10);
                // uvShape *= uv_slice;
                //
                // float insideX = step(0.0, uvShape.x) * (1.0 - step(1.0, uvShape.x));
                // float insideY = step(0.0, uvShape.y) * (1.0 - step(1.0, uvShape.y));
                // float inside = insideX * insideY;
                //
                // uvShape = lerp(float2(0.5,0.5),uvShape, inside);

                // float2 moved_center = floor(moved_p) + float2(0.5, 0.5);
                //


                // float s = SAMPLE_TEXTURE2D(_ShapeMaskTex, sampler_ShapeMaskTex, uvShape).r;
                // s = smoothstep(0.4, 0.75, s);
                // float shapeMask = s * _ShapeIntensity;

                // return float4(center.x, center.y, 0, 1);
                // return float4( shape_move_dir.x, shape_move_dir.y, 0, 1);
                // uvShape = saturate(uvShape);
                // return float4(uvShape.x, uvShape.y, 0, shapemask);

                // return float4(col_drawLine, col_drawLine, col_drawLine, 1);
                // return float4(uv_drawLine.x,uv_drawLine.y, 0, 1);

                // return float4(col);
                
                // 取消discard
                col.a +=0.001;

                /*ase_frag_code:IN=VertexOutput*/
                float4 Color = /*ase_frag_out:Color;Float4;1;-1;_Color*/float4(1, 1, 1, 1)/*end*/;
                float4 Mask = /*ase_frag_out:Mask;Float4;2;-1;_Mask*/float4(1, 1, 1, 1)/*end*/;
                float3 Normal = /*ase_frag_out:Normal;Float3;3;-1;_Normal*/float3(0, 0, 1)/*end*/;

                #if ETC1_EXTERNAL_ALPHA
                float4 alpha = SAMPLE_TEXTURE2D(_AlphaTex, sampler_AlphaTex, IN.texCoord0.xy);
                Color.a = lerp(Color.a, alpha.r, _EnableAlphaTexture);
                #endif

                Color *= col;

                SurfaceData2D surfaceData;
                InitializeSurfaceData(Color.rgb, Color.a, Mask, surfaceData);
                InputData2D inputData;
                InitializeInputData(IN.texCoord0.xy, half2(IN.screenPosition.xy / IN.screenPosition.w), inputData);
                SETUP_DEBUG_DATA_2D(inputData, positionWS);
                return CombinedShapeLightShared(surfaceData, inputData);
            }
            ENDHLSL
        }

        /*ase_pass*/
        Pass
        {
            /*ase_hide_pass:SyncP*/
            Name "Sprite Normal"
            Tags
            {
                "LightMode" = "NormalsRendering"
            }

            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZTest LEqual
            ZWrite Off
            Offset 0,0
            ColorMask RGBA
            /*ase_stencil*/

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #define _SURFACE_TYPE_TRANSPARENT 1
            #define SHADERPASS SHADERPASS_SPRITENORMAL

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Texture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/TextureStack.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ShaderGraphFunctions.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/NormalsRenderingShared.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Editor/ShaderGraph/Includes/ShaderPass.hlsl"

            /*ase_pragma*/

            /*ase_globals*/

            struct VertexInput
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float4 uv0 : TEXCOORD0;
                float4 color : COLOR;
                /*ase_vdata:p=p;n=n;t=t;c=c;uv0=tc0*/
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VertexOutput
            {
                float4 clipPos : SV_POSITION;
                float4 texCoord0 : TEXCOORD0;
                float4 color : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                /*ase_interp(5,):sp=sp;uv0=tc0;c=tc1;wn=tc2;wt=tc3;wbt=tc4*/
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            /*ase_funcs*/

            VertexOutput vert(VertexInput v /*ase_vert_input*/)
            {
                VertexOutput o = (VertexOutput)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                /*ase_vert_code:v=VertexInput;o=VertexOutput*/
                #ifdef ASE_ABSOLUTE_VERTEX_POS
                float3 defaultVertexValue = v.vertex.xyz;
                #else
                float3 defaultVertexValue = float3(0, 0, 0);
                #endif
                float3 vertexValue = /*ase_vert_out:Vertex Offset;Float3;3;-1;_Vertex*/defaultVertexValue/*end*/;
                #ifdef ASE_ABSOLUTE_VERTEX_POS
                v.vertex.xyz = vertexValue;
                #else
                v.vertex.xyz += vertexValue;
                #endif
                v.normal = /*ase_vert_out:Vertex Normal;Float3;4;-1;_VNormal*/v.normal/*end*/;
                v.tangent.xyz = /*ase_vert_out:Vertex Tangent;Float3;5;-1;_VTangent*/v.tangent.xyz/*end*/;

                VertexPositionInputs vertexInput = GetVertexPositionInputs(v.vertex.xyz);

                o.texCoord0 = v.uv0;
                o.color = v.color;
                o.clipPos = vertexInput.positionCS;

                float3 normalWS = TransformObjectToWorldNormal(v.normal);
                o.normalWS = -GetViewForwardDir();
                float4 tangentWS = float4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w);
                o.tangentWS = normalize(tangentWS);
                half crossSign = (tangentWS.w > 0.0 ? 1.0 : -1.0) * GetOddNegativeScale();
                o.bitangentWS = crossSign * cross(normalWS, tangentWS.xyz) * tangentWS.w;
                return o;
            }

            half4 frag(VertexOutput IN /*ase_frag_input*/) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                /*ase_frag_code:IN=VertexOutput*/
                float4 Color = /*ase_frag_out:Color;Float4;1;-1;_Color*/float4(1, 1, 1, 1)/*end*/;
                float3 Normal = /*ase_frag_out:Normal;Float3;2;-1;_Normal*/float3(0, 0, 1)/*end*/;

                Color *= IN.color;

                return NormalsRenderingShared(Color, Normal, IN.tangentWS.xyz, IN.bitangentWS, IN.normalWS);
            }
            ENDHLSL
        }

        /*ase_pass*/
        Pass
        {
            /*ase_hide_pass:SyncP*/
            Name "Sprite Forward"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZTest LEqual
            ZWrite Off
            Offset 0,0
            ColorMask RGBA
            /*ase_stencil*/

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag


            #define _SURFACE_TYPE_TRANSPARENT 1
            #define SHADERPASS SHADERPASS_SPRITEFORWARD

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Texture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/TextureStack.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ShaderGraphFunctions.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Editor/ShaderGraph/Includes/ShaderPass.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/SurfaceData2D.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Debug/Debugging2D.hlsl"

            /*ase_pragma*/

            /*ase_globals*/

            struct VertexInput
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float4 uv0 : TEXCOORD0;
                float4 color : COLOR;
                /*ase_vdata:p=p;n=n;t=t;c=c;uv0=tc0*/
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VertexOutput
            {
                float4 clipPos : SV_POSITION;
                float4 texCoord0 : TEXCOORD0;
                float4 color : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                /*ase_interp(3,):sp=sp;uv0=tc0;c=tc1*/
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            #if ETC1_EXTERNAL_ALPHA
            TEXTURE2D (_AlphaTex); SAMPLER (sampler_AlphaTex);
            float _EnableAlphaTexture;
            #endif

            /*ase_funcs*/

            VertexOutput vert(VertexInput v /*ase_vert_input*/)
            {
                VertexOutput o = (VertexOutput)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                /*ase_vert_code:v=VertexInput;o=VertexOutput*/
                #ifdef ASE_ABSOLUTE_VERTEX_POS
                float3 defaultVertexValue = v.vertex.xyz;
                #else
                float3 defaultVertexValue = float3(0, 0, 0);
                #endif
                float3 vertexValue = /*ase_vert_out:Vertex Offset;Float3;3;-1;_Vertex*/defaultVertexValue/*end*/;
                #ifdef ASE_ABSOLUTE_VERTEX_POS
                v.vertex.xyz = vertexValue;
                #else
                v.vertex.xyz += vertexValue;
                #endif
                v.normal = /*ase_vert_out:Vertex Normal;Float3;4;-1;_VNormal*/v.normal/*end*/;
                v.tangent.xyz = /*ase_vert_out:Vertex Tangent;Float3;5;-1;_VTangent*/v.tangent.xyz/*end*/;

                VertexPositionInputs vertexInput = GetVertexPositionInputs(v.vertex.xyz);

                o.texCoord0 = v.uv0;
                o.color = v.color;
                o.clipPos = vertexInput.positionCS;
                o.positionWS = vertexInput.positionWS;

                return o;
            }

            half4 frag(VertexOutput IN /*ase_frag_input*/) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                /*ase_local_var:wp*/
                float3 positionWS = IN.positionWS.xyz;

                /*ase_frag_code:IN=VertexOutput*/
                float4 Color = /*ase_frag_out:Color;Float4;1;-1;_Color*/float4(1, 1, 1, 1)/*end*/;

                #if defined(DEBUG_DISPLAY)
                SurfaceData2D surfaceData;
                InitializeSurfaceData(Color.rgb, Color.a, surfaceData);
                InputData2D inputData;
                InitializeInputData(positionWS.xy, half2(IN.texCoord0.xy), inputData);
                half4 debugColor = 0;

                SETUP_DEBUG_DATA_2D(inputData, positionWS);

                if (CanDebugOverrideOutputColor(surfaceData, inputData, debugColor))
                {
                    return debugColor;
                }
                #endif

                #if ETC1_EXTERNAL_ALPHA
                float4 alpha = SAMPLE_TEXTURE2D(_AlphaTex, sampler_AlphaTex, IN.texCoord0.xy);
                Color.a = lerp(Color.a, alpha.r, _EnableAlphaTexture);
                #endif

                Color *= IN.color;

                return Color;
            }
            ENDHLSL
        }
        /*ase_pass*/
        Pass
        {
            /*ase_hide_pass*/
            Name "SceneSelectionPass"
            Tags
            {
                "LightMode" = "SceneSelectionPass"
            }

            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #define _SURFACE_TYPE_TRANSPARENT 1
            #define ATTRIBUTES_NEED_NORMAL
            #define ATTRIBUTES_NEED_TANGENT
            #define FEATURES_GRAPH_VERTEX
            #define SHADERPASS SHADERPASS_DEPTHONLY
            #define SCENESELECTIONPASS 1


            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Texture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/TextureStack.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ShaderGraphFunctions.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Editor/ShaderGraph/Includes/ShaderPass.hlsl"

            /*ase_pragma*/

            /*ase_globals*/

            struct VertexInput
            {
                float3 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                /*ase_vdata:p=p;n=n;t=t*/
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VertexOutput
            {
                float4 clipPos : SV_POSITION;
                /*ase_interp(0,):sp=sp*/
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };


            int _ObjectId;
            int _PassValue;

            /*ase_funcs*/

            VertexOutput vert(VertexInput v /*ase_vert_input*/)
            {
                VertexOutput o = (VertexOutput)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                /*ase_vert_code:v=VertexInput;o=VertexOutput*/
                #ifdef ASE_ABSOLUTE_VERTEX_POS
                float3 defaultVertexValue = v.vertex.xyz;
                #else
                float3 defaultVertexValue = float3(0, 0, 0);
                #endif
                float3 vertexValue = /*ase_vert_out:Vertex Offset;Float3;1;-1;_Vertex*/defaultVertexValue/*end*/;
                #ifdef ASE_ABSOLUTE_VERTEX_POS
                v.vertex.xyz = vertexValue;
                #else
                v.vertex.xyz += vertexValue;
                #endif

                VertexPositionInputs vertexInput = GetVertexPositionInputs(v.vertex.xyz);
                float3 positionWS = TransformObjectToWorld(v.vertex);
                o.clipPos = TransformWorldToHClip(positionWS);

                return o;
            }

            half4 frag(VertexOutput IN/*ase_frag_input*/) : SV_TARGET
            {
                /*ase_frag_code:IN=VertexOutput*/
                float4 Color = /*ase_frag_out:Color;Float4;0;-1;_Color*/float4(1, 1, 1, 1)/*end*/;

                half4 outColor = half4(_ObjectId, _PassValue, 1.0, 1.0);
                return outColor;
            }
            ENDHLSL
        }

        /*ase_pass*/
        Pass
        {
            /*ase_hide_pass*/
            Name "ScenePickingPass"
            Tags
            {
                "LightMode" = "Picking"
            }

            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #define _SURFACE_TYPE_TRANSPARENT 1
            #define ATTRIBUTES_NEED_NORMAL
            #define ATTRIBUTES_NEED_TANGENT
            #define FEATURES_GRAPH_VERTEX
            #define SHADERPASS SHADERPASS_DEPTHONLY
            #define SCENEPICKINGPASS 1


            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Texture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/TextureStack.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ShaderGraphFunctions.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Editor/ShaderGraph/Includes/ShaderPass.hlsl"

            /*ase_pragma*/

            /*ase_globals*/

            struct VertexInput
            {
                float3 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                /*ase_vdata:p=p;n=n;t=t*/
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VertexOutput
            {
                float4 clipPos : SV_POSITION;
                /*ase_interp(0,):sp=sp*/
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 _SelectionID;

            /*ase_funcs*/

            VertexOutput vert(VertexInput v /*ase_vert_input*/)
            {
                VertexOutput o = (VertexOutput)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                /*ase_vert_code:v=VertexInput;o=VertexOutput*/
                #ifdef ASE_ABSOLUTE_VERTEX_POS
                float3 defaultVertexValue = v.vertex.xyz;
                #else
                float3 defaultVertexValue = float3(0, 0, 0);
                #endif
                float3 vertexValue = /*ase_vert_out:Vertex Offset;Float3;1;-1;_Vertex*/defaultVertexValue/*end*/;
                #ifdef ASE_ABSOLUTE_VERTEX_POS
                v.vertex.xyz = vertexValue;
                #else
                v.vertex.xyz += vertexValue;
                #endif

                VertexPositionInputs vertexInput = GetVertexPositionInputs(v.vertex.xyz);
                float3 positionWS = TransformObjectToWorld(v.vertex);
                o.clipPos = TransformWorldToHClip(positionWS);

                return o;
            }

            half4 frag(VertexOutput IN /*ase_frag_input*/) : SV_TARGET
            {
                /*ase_frag_code:IN=VertexOutput*/
                float4 Color = /*ase_frag_out:Color;Float4;0;-1;_Color*/float4(1, 1, 1, 1)/*end*/;
                half4 outColor = _SelectionID;
                return outColor;
            }
            ENDHLSL
        }
        /*ase_pass_end*/
    }
    CustomEditor "ASEMaterialInspector"
    FallBack "Hidden/InternalErrorShader"
}