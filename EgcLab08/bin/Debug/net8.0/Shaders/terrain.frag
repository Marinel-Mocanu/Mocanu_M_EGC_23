#version 330 core



in vec3 vWorldPos;
in vec3 vNormal;
in vec3 vBase;
in vec2 vUV;

// Uniformele cadrului
uniform vec3 uViewPos;
uniform vec3 uLightPos;
uniform vec3 uLightColor;
uniform float uTime;

// Lumina directionala a soarelui / lunii (calculata in C#)
uniform vec3 uSunDir;
uniform vec3 uSunColor;
uniform vec3 uSkyAmbient;
uniform float uPointIntensity;

// Parametri reglabili cu sagetile (Param)
uniform float uWaterLevel;
uniform float uSnowHeight;
uniform float uAmbientStrength;

out vec4 FragColor;

void main()
{
    vec3 geomN = normalize(vNormal);
    float h = vWorldPos.y;

    // 1. Masca pentru apa (plata la y <= uWaterLevel)
    float isWater = 1.0 - smoothstep(uWaterLevel - 0.004, uWaterLevel + 0.006, h);

    // Apa are normala verticala (plata), cu o unduire foarte fina pentru reflexii
    vec2 ripple = 0.012 * vec2(
        sin(vWorldPos.x * 5.0 + uTime * 1.4),
        cos(vWorldPos.z * 5.0 - uTime * 1.1)
    );
    vec3 waterN = normalize(vec3(ripple.x, 1.0, ripple.y));
    vec3 N = normalize(mix(geomN, waterN, isWater));

    // 2. Culoarea terenului in functie de inaltime si de panta (N.y = dot(N, sus))
    float relH = h - uWaterLevel;
    float slopeFlat = geomN.y; // 1 = teren orizontal, 0 = perete vertical

    vec3 deepWaterCol = vec3(0.05, 0.20, 0.48);
    vec3 shallowWaterCol = vec3(0.10, 0.36, 0.64);
    vec3 waterCol = mix(shallowWaterCol, deepWaterCol, clamp(0.45 - relH * 2.0, 0.0, 1.0));

    vec3 sandCol  = vec3(0.84, 0.77, 0.56);
    vec3 grassCol = vec3(0.22, 0.50, 0.16);
    vec3 rockCol  = vec3(0.41, 0.39, 0.36);
    vec3 snowCol  = vec3(0.95, 0.97, 1.00);

    // Nisip langa apa -> iarba mai sus
    float grassMask = smoothstep(0.03, 0.14, relH);
    vec3 groundCol = mix(sandCol, grassCol, grassMask);

    // Pantele abrupte devin stanca (N.y mic -> stanca, N.y mare -> iarba)
    float rockMask = 1.0 - smoothstep(0.60, 0.85, slopeFlat);
    groundCol = mix(groundCol, rockCol, rockMask * smoothstep(0.04, 0.16, relH));

    // Zapada pe varfurile inalte (mai putin pe stancile foarte abrupte)
    float snowMask = smoothstep(uSnowHeight - 0.12, uSnowHeight + 0.14, relH)
                   * smoothstep(0.48, 0.74, slopeFlat);
    groundCol = mix(groundCol, snowCol, snowMask);

    vec3 albedo = mix(groundCol, waterCol, isWater) * vBase;

    // 3. Proprietati speculare: apa este lucioasa, zapada usor lucioasa, solul mat
    float ks = mix(mix(0.06, 0.22, snowMask), 0.95, isWater);
    float shininess = mix(mix(12.0, 32.0, snowMask), 96.0, isWater);

    // 4. Bonus: ocluzie ambientala in vai (lumina ambientala mai slaba la altitudine joasa)
    float valleyAO = mix(0.38, 1.15, clamp((relH + 0.15) / 1.15, 0.0, 1.0));
    vec3 ambient = uAmbientStrength * valleyAO * uSkyAmbient * albedo;

    vec3 V = normalize(uViewPos - vWorldPos);

    // 5. Lumina 1: Soarele / Luna (lumina directionala)
    vec3 L_sun = normalize(uSunDir);
    float diffSun = max(dot(N, L_sun), 0.0);
    vec3 R_sun = reflect(-L_sun, N);
    float specSun = (diffSun > 0.0) ? pow(max(dot(R_sun, V), 0.0), shininess) : 0.0;
    vec3 sunLight = (diffSun * albedo + ks * specSun * vec3(1.0)) * uSunColor;

    // 6. Lumina 2: Baliza / Lampa de observare (lumina punctiforma cu atenuare)
    vec3 toPoint = uLightPos - vWorldPos;
    float dist = length(toPoint);
    vec3 L_pt = toPoint / max(dist, 0.0001);
    float attenuation = 1.0 / (1.0 + 0.06 * dist + 0.015 * dist * dist);
    float diffPt = max(dot(N, L_pt), 0.0);
    vec3 R_pt = reflect(-L_pt, N);
    float specPt = (diffPt > 0.0) ? pow(max(dot(R_pt, V), 0.0), shininess) : 0.0;
    vec3 pointLight = uPointIntensity * attenuation * (diffPt * albedo + ks * specPt * vec3(1.0)) * uLightColor;

    // 7. Usoara ceata atmosferica la orizont in culoarea cerului
    float fogFactor = smoothstep(13.0, 26.0, length(vWorldPos - uViewPos));
    vec3 finalColor = mix(ambient + sunLight + pointLight, uSkyAmbient * 0.75, fogFactor * 0.45);

    FragColor = vec4(finalColor, 1.0);
}