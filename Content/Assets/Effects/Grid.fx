#if OPENGL
	#define SV_POSITION POSITION
	#define VS_SHADERMODEL vs_3_0
	#define PS_SHADERMODEL ps_3_0
#else
	#define VS_SHADERMODEL vs_4_0_level_9_1
	#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

float4x4 ViewProjection;
float3 CameraPosition;
float GridSize = 1.0;
float MajorGridEvery = 10.0;
float FadeDistance = 100.0;
float GridAlpha = 1.0;

struct VSInput
{
	float4 Position : POSITION0;
};

struct VSOutput
{
	float4 Position : SV_POSITION;
	float3 WorldPos : TEXCOORD0;
};

VSOutput MainVS(VSInput input)
{
	VSOutput output;
	output.WorldPos = input.Position.xyz;
	output.Position = mul(input.Position, ViewProjection);
	return output;
}

float4 MainPS(VSOutput input) : COLOR
{
	float2 worldXZ = input.WorldPos.xz;

	// Screen-space derivatives for antialiasing
	float2 dWorldX = ddx(worldXZ);
	float2 dWorldY = ddy(worldXZ);
	float2 lineWidth = abs(dWorldX) + abs(dWorldY);

	// Minor grid lines
	float2 minorCoord = frac(worldXZ / GridSize + 0.5) - 0.5;
	float2 minorAA = abs(minorCoord) / lineWidth * GridSize;
	float minorLine = 1.0 - saturate(min(minorAA.x, minorAA.y));

	// Major grid lines
	float majorSize = GridSize * MajorGridEvery;
	float2 majorCoord = frac(worldXZ / majorSize + 0.5) - 0.5;
	float2 majorAA = abs(majorCoord) / lineWidth * majorSize;
	float majorLine = 1.0 - saturate(min(majorAA.x, majorAA.y));

	// Axis lines (X axis = red along X, Z axis = blue along Z)
	float2 axisAA = abs(worldXZ) / lineWidth;
	float xAxisLine = 1.0 - saturate(axisAA.y); // Z near 0 => X axis
	float zAxisLine = 1.0 - saturate(axisAA.x); // X near 0 => Z axis

	// Colors
	float3 minorColor = float3(0.165, 0.165, 0.235); // #2A2A3C
	float3 majorColor = float3(0.227, 0.227, 0.314); // #3A3A50
	float3 xAxisColor = float3(0.973, 0.443, 0.443); // #F87171
	float3 zAxisColor = float3(0.376, 0.647, 0.980); // #60A5FA

	// Composite: start with minor, layer major on top, then axes
	float3 color = minorColor;
	float alpha = minorLine * 0.3;

	// Major overwrites minor where present
	color = lerp(color, majorColor, majorLine);
	alpha = lerp(alpha, 0.6, majorLine);

	// X axis (red) overwrites where present
	color = lerp(color, xAxisColor, xAxisLine);
	alpha = lerp(alpha, 0.7, xAxisLine);

	// Z axis (blue) overwrites where present
	color = lerp(color, zAxisColor, zAxisLine);
	alpha = lerp(alpha, 0.7, zAxisLine);

	// Distance fade
	float dist = length(worldXZ - CameraPosition.xz);
	float fade = 1.0 - saturate(dist / FadeDistance);
	alpha *= fade * GridAlpha;

	return float4(color, alpha);
}

technique GridDrawing
{
	pass P0
	{
		VertexShader = compile VS_SHADERMODEL MainVS();
		PixelShader = compile PS_SHADERMODEL MainPS();
	}
};
