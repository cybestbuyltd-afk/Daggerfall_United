// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2016 Gavin Clayton
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Web Site:        http://www.dfworkshop.net
// Contact:         Gavin Clayton (interkarma@dfworkshop.net)
// Project Page:    https://github.com/Interkarma/daggerfall-unity

Shader "Daggerfall/BillboardBatch" {
	// Efficient transparent-cutout styled billboard batch.
	// NOTES:
	//  - Use this shader for best billboard performance.
	//  - Does not work with VertexLit path.
	Properties {
		_Color("Color", Color) = (1,1,1,1)
		_Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
		_MainTex("Albedo Map", 2D) = "white" {}
		_BumpMap("Normal Map", 2D) = "bump" {}
		_EmissionMap("Emission Map", 2D) = "white" {}
		_EmissionColor("Emission Color", Color) = (0,0,0)
		_UpVector ("Up Vector (XYZ)", Vector) = (0,1,0,0)
	}
	SubShader {
		Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
		LOD 200
		
		CGPROGRAM
		#pragma target 3.0
		#pragma surface surf Lambert alphatest:_Cutoff vertex:vert addshadow

		half4 _Color;
		sampler2D _MainTex;
		sampler2D _BumpMap;
		sampler2D _EmissionMap;
		half4 _EmissionColor;
		float3 _UpVector;

		// Set globally by BillboardFacing (VR): face the head position instead of matching camera facing
		float _DaggerfallBillboardFaceCamera;
		float4 _DaggerfallBillboardCameraPos;
		float _DaggerfallBillboardFixedFacing;
		float _DaggerfallBillboardPlane;

		struct Input {
			float2 uv_MainTex;
			float2 uv_BumpMap;
			float2 uv_EmissionMap;
		};

		void vert (inout appdata_full v)
		{
			// Direction we are viewing the billboard from
			float3 viewDirection = UNITY_MATRIX_V._m02_m12_m22;
			// Reason: camera facing makes trees and signs spin with the headset
			if (_DaggerfallBillboardFaceCamera > 0.5)
			{
				float3 toCamera = _DaggerfallBillboardCameraPos.xyz - mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
				toCamera -= _UpVector * dot(toCamera, _UpVector);
				if (dot(toCamera, toCamera) > 0.0001)
					viewDirection = normalize(toCamera);
			}
			if (_DaggerfallBillboardFixedFacing > 0.5)
			{
				float angle = frac(sin(dot(v.vertex.xz, float2(12.9898, 78.233))) * 43758.5453) * 6.2831853 + _DaggerfallBillboardPlane * 1.5707963;
				float3 fixedDirection = float3(sin(angle), 0, cos(angle));
				float3 toViewer = _DaggerfallBillboardCameraPos.xyz - mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
				viewDirection = dot(fixedDirection, toViewer) < 0 ? -fixedDirection : fixedDirection;
			}
			float3 rightVector = normalize(cross(viewDirection, _UpVector));

			// Transform billboard normal for lighting support
			// Comment out this line to stop light changing as billboards rotate
			v.normal = mul((float3x3)UNITY_MATRIX_V, v.normal);

			// Offset vertices based on corners scaled by size
			v.vertex.xyz += rightVector * (v.tangent.z - 0.5) * v.tangent.x;
			v.vertex.xyz += _UpVector * (v.tangent.w - 0.5) * v.tangent.y;
		}

		void surf (Input IN, inout SurfaceOutput o)
		{
			half4 albedo = tex2D(_MainTex, IN.uv_MainTex) * _Color;
			half3 emission = tex2D(_EmissionMap, IN.uv_EmissionMap).rgb * _EmissionColor;
			o.Albedo = albedo.rgb - emission; // Emission cancels out other lights
			o.Alpha = albedo.a;
			o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_BumpMap));
			o.Emission = emission;
		}
		ENDCG
	} 
	FallBack "Transparent/VertexLit"
}