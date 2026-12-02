#version 330 core

in vec3 vWorldPos;
in vec3 vNormal;
in vec3 vBase;
in vec2 vUV;

uniform vec3 uViewPos;
uniform vec3 uLightPos;
uniform vec3 uLightColor;

uniform vec3 uSunDir;
uniform vec3 uSunColor;
uniform vec3 uSkyAmbient;
uniform float uPointIntensity;

uniform float uKs;
uniform float uShininess;

out vec4 FragColor;

void main()
{
    vec3 N = normalize(vNormal);
    vec3 V = normalize(uViewPos - vWorldPos);

    vec3 ambient = 0.25 * uSkyAmbient * vBase;

    // Lumina directionala (soare)
    vec3 L_sun = normalize(uSunDir);
    float diffSun = max(dot(N, L_sun), 0.0);
    vec3 R_sun = reflect(-L_sun, N);
    float specSun = (diffSun > 0.0) ? pow(max(dot(R_sun, V), 0.0), uShininess) : 0.0;
    vec3 sunLight = (diffSun * vBase + uKs * specSun * vec3(1.0)) * uSunColor;

    // Lumina punctiforma (baliza)
    vec3 toPoint = uLightPos - vWorldPos;
    float dist = length(toPoint);
    vec3 L_pt = toPoint / max(dist, 0.0001);
    float attenuation = 1.0 / (1.0 + 0.06 * dist + 0.015 * dist * dist);
    float diffPt = max(dot(N, L_pt), 0.0);
    vec3 R_pt = reflect(-L_pt, N);
    float specPt = (diffPt > 0.0) ? pow(max(dot(R_pt, V), 0.0), uShininess) : 0.0;
    vec3 pointLight = uPointIntensity * attenuation * (diffPt * vBase + uKs * specPt * vec3(1.0)) * uLightColor;

    FragColor = vec4(ambient + sunLight + pointLight, 1.0);
}