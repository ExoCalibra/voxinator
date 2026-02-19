#version 330 core
in vec2 TexCoord;
in vec3 Normal;
in vec3 FragPos;
out vec4 FragColor;

uniform vec3 viewPos; // Camera position
uniform sampler2D textureAtlas;
uniform float fogNear;
uniform float fogFar;

uniform vec4 overrideColor = vec4(1,1,1,1);
uniform bool useOverrideColor = false;

void main()
{
    // 1. Lighting
    vec3 lightDir = normalize(vec3(0.5, 1.0, 0.3));
    vec3 norm = normalize(Normal);
    
    // Balanced lighting: Lit faces are natural, far-facing faces go to black
    float dotNL = dot(norm, lightDir);
    float lightIntensity = clamp(dotNL * 0.6 + 0.4, 0.0, 1.0);
    
    // Deep black for the truly unlit faces (pointing away)
    if (dotNL < 0.0) lightIntensity *= smoothstep(-0.6, 0.0, dotNL);

    vec3 blockColor = texture(textureAtlas, TexCoord).rgb;
    float alpha = texture(textureAtlas, TexCoord).a;

    if (useOverrideColor) {
        blockColor = overrideColor.rgb;
        alpha *= overrideColor.a;
    }

    // Vertical shading (deeper = slightly darker)
    float heightFactor = clamp(FragPos.y / 120.0, 0.6, 1.0);
    vec3 result = lightIntensity * blockColor * heightFactor;

    // 2. Fog
    float distance = length(viewPos - FragPos);
    
    float fogFactor = clamp((fogFar - distance) / (fogFar - fogNear), 0.0, 1.0);
    
    vec3 skyColor = vec3(0.5, 0.7, 1.0);
    
    vec4 finalColor = vec4(mix(skyColor, result, fogFactor), alpha);

    // If we're using override color and it has transparency, we might want to skip sky mixing or do it differently
    if (useOverrideColor && overrideColor.a < 1.0) {
        finalColor = vec4(result, overrideColor.a);
    }

    FragColor = finalColor;
}
