#version 330 core

// Iluminarea PHONG: aceeasi formula ca in lit.vert, calculata pentru fiecare FRAGMENT,
// cu normala interpolata (sectiunea 5.2).

in vec3 vWorldPos;
in vec3 vNormal;
in vec3 vBase;

uniform vec3 uLightPos;
uniform vec3 uLightColor;
uniform vec3 uViewPos;
uniform vec3 uAttenuation;   // P6*: (kc, kl, kq); (1, 0, 0) = fara atenuare (tasta G)
uniform bool uBlinn;         // P6*: Blinn-Phong in loc de Phong (tasta B)

uniform float uKa;
uniform float uKd;
uniform float uKs;
uniform float uShininess;

out vec4 FragColor;

void main()
{
    // TODO 8.4: interiorul triunghiurilor devine mai intunecat deoarece interpolarea liniara scurteaza normal la o lungime sub 1, ceea ce miscoreaza iluminarea. 
    vec3 N = normalize(vNormal);
    vec3 L = normalize(uLightPos - vWorldPos);

    // 1. Componenta ambientala si difuza (Lambert)
    float diffuse = max(dot(N, L), 0.0);
    vec3 color = uKa * vBase + uKd * diffuse * vBase * uLightColor;

    // 2. Componenta speculara (Phong)
    if (diffuse > 0.0)
    {
        vec3 V = normalize(uViewPos - vWorldPos);
        vec3 R = reflect(-L, N);
        float specular = pow(max(dot(R, V), 0.0), uShininess);
        color += uKs * specular * uLightColor;
    }
   

    // TODO 8.6* (facultativ): (a) cu uBlinn = true, specular = pow(max(dot(N, H), 0.0), 4.0 * uShininess),
    //   unde H = normalize(L + V); (b) atenuarea 1 / (kc + kl * d + kq * d * d), cu (kc, kl, kq) = uAttenuation,
    //   aplicata componentelor difuza si speculara (sectiunea 6).

    FragColor = vec4(color, 1.0);
}
