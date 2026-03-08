#if OPENGL
	#define SV_POSITION POSITION
	#define VS_SHADERMODEL vs_3_0
	#define PS_SHADERMODEL ps_3_0
#else
	#define VS_SHADERMODEL vs_4_0_level_9_1
	#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

float4x4 World;
float4x4 View;
float4x4 Projection;
float3 LightDirection = float3(0.4, 0.7, 0.5);
float AmbientIntensity = 0.25;
float4 TintColor = float4(1, 1, 1, 1);
float4 ClipPlane = float4(0, 0, 0, 0);

Texture2D PaletteTexture;;

sampler2D PaletteTextureSampler = sampler_state
{
	Texture = <PaletteTexture>;
};

struct VertexShaderInput
{
	float4 Position : POSITION0;
	float3 Normal : NORMAL0;
	float2 TexCoord : TEXCOORD0;
};

struct VertexShaderOutput
{
	float4 Position : SV_POSITION;
	float2 TexCoord : TEXCOORD0;
	float3 WorldNormal : TEXCOORD1;
	float4 WorldPosition : TEXCOORD2;
};

VertexShaderOutput MainVS(VertexShaderInput input)
{
	VertexShaderOutput output;
	float4 worldPosition = mul(input.Position, World);
	float4 viewPosition = mul(worldPosition, View);
	output.Position = mul(viewPosition, Projection);
	output.WorldNormal = mul(input.Normal, (float3x3)World);
	output.TexCoord = input.TexCoord;
	output.WorldPosition = worldPosition;
	return output;
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
	clip(dot(input.WorldPosition, ClipPlane));

	float4 texColor = tex2D(PaletteTextureSampler, input.TexCoord);
	float NdotL = max(0, dot(normalize(input.WorldNormal), normalize(-LightDirection)));
	float lightFactor = AmbientIntensity + (1 - AmbientIntensity) * NdotL;
	return texColor * lightFactor * TintColor;
}

float4 MainPSNoClip(VertexShaderOutput input) : COLOR
{
	float4 texColor = tex2D(PaletteTextureSampler, input.TexCoord);
	float NdotL = max(0, dot(normalize(input.WorldNormal), normalize(-LightDirection)));
	float lightFactor = AmbientIntensity + (1 - AmbientIntensity) * NdotL;
	return texColor * lightFactor * TintColor;
}

technique FlatShaded
{
	pass P0
	{
		VertexShader = compile VS_SHADERMODEL MainVS();
		PixelShader = compile PS_SHADERMODEL MainPS();
	}
};

technique FlatShadedNoClip
{
	pass P0
	{
		VertexShader = compile VS_SHADERMODEL MainVS();
		PixelShader = compile PS_SHADERMODEL MainPSNoClip();
	}
};
