// Fond sombre et semi-transparent, dessiné par-dessus le décor (ZTest Always).
// Sert derrière les sous-titres du 911 : la route ou un mur ne les barrent plus (vidéo du 7 décembre).
// Compatible avec le rendu stéréo en une passe (Meta Quest).
Shader "PremiersGestes/FondSurTout"
{
    Properties
    {
        _Color ("Couleur", Color) = (0.05, 0.06, 0.08, 0.78)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay-1" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "FondSurTout"
            Tags { "LightMode" = "UniversalForward" }
            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes entree)
            {
                Varyings sortie = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(entree);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(sortie);
                sortie.positionCS = TransformObjectToHClip(entree.positionOS.xyz);
                return sortie;
            }

            half4 frag(Varyings entree) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entree);
                return _Color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
