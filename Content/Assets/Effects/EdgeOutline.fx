#if OPENGL
	#define SV_POSITION POSITION
	#define VS_SHADERMODEL vs_3_0
	#define PS_SHADERMODEL ps_3_0
#else
	#define VS_SHADERMODEL vs_4_0_level_9_1
	#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

float4x4 WorldViewProjection;
float4x4 World;
float4 LineColor = float4(0.102, 0.102, 0.157, 1.0);
float4 ClipPlane = float4(0, 0, 0, 0);

struct VertexShaderInput
{
	float4 Position : POSITION0;
};

struct VertexShaderOutput
{
	float4 Position : SV_POSITION;
	float4 WorldPosition : TEXCOORD0;
};

VertexShaderOutput MainVS(VertexShaderInput input)
{
	VertexShaderOutput output;
	output.Position = mul(input.Position, WorldViewProjection);
	output.WorldPosition = mul(input.Position, World);
	return output;
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
	clip(dot(input.WorldPosition, ClipPlane));

	return LineColor;
}

float4 MainPSNoClip(VertexShaderOutput input) : COLOR
{
	return LineColor;
}

technique EdgeOutlineDrawing
{
	pass P0
	{
		VertexShader = compile VS_SHADERMODEL MainVS();
		PixelShader = compile PS_SHADERMODEL MainPS();
	}
};

technique EdgeOutlineDrawingNoClip
{
	pass P0
	{
		VertexShader = compile VS_SHADERMODEL MainVS();
		PixelShader = compile PS_SHADERMODEL MainPSNoClip();
	}
};
