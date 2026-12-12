shader_type canvas_item;
render_mode unshaded;

// 아웃라인 쉐이더 - 유닛 선택/호버 시 글로우 효과

uniform sampler2D texture_albedo : hint_albedo;

// 아웃라인 설정
uniform float outline_width : hint_range(0.0, 10.0) = 2.0;
uniform vec4 outline_color : hint_color = vec4(1.0, 1.0, 0.2, 1.0); // 기본: 노란색
uniform float outline_intensity : hint_range(0.0, 2.0) = 1.0;

// 펄스 애니메이션
uniform bool pulse_enabled = true;
uniform float pulse_speed : hint_range(0.5, 5.0) = 2.0;
uniform float pulse_min_width : hint_range(0.0, 5.0) = 1.0;
uniform float pulse_max_width : hint_range(0.0, 10.0) = 3.0;

// 내부 글로우
uniform bool inner_glow_enabled = true;
uniform vec4 inner_glow_color : hint_color = vec4(1.0, 1.0, 0.2, 0.3);
uniform float inner_glow_intensity : hint_range(0.0, 1.0) = 0.5;

// 외부 글로우 (블룸 효과)
uniform bool outer_glow_enabled = false;
uniform vec4 outer_glow_color : hint_color = vec4(1.0, 0.8, 0.1, 0.2);
uniform float outer_glow_radius : hint_range(0.0, 20.0) = 8.0;
uniform float outer_glow_intensity : hint_range(0.0, 1.0) = 0.3;

// 희귀도별 컬러 프리셋
// Common: 회색 (0.7, 0.7, 0.7)
// Uncommon: 녹색 (0.2, 1.0, 0.2)
// Rare: 파란색 (0.2, 0.5, 1.0)
// Epic: 보라색 (0.7, 0.2, 1.0)
// Legendary: 주황색 (1.0, 0.5, 0.1)
// Mythic: 분홍/마젠타 (1.0, 0.0, 1.0)

void fragment() {
    vec4 albedo_tex = texture(texture_albedo, UV);

    // 투명 픽셀은 스킵
    if (albedo_tex.a < 0.01) {
        discard;
    }

    // 기본 컬러 출력
    COLOR = albedo_tex;

    // 아웃라인 계산 (Sobel 필터 방식)
    float outline = 0.0;
    float current_width = outline_width;

    // 펄스 애니메이션
    if (pulse_enabled) {
        float pulse = sin(TIME * pulse_speed) * 0.5 + 0.5;
        current_width = mix(pulse_min_width, pulse_max_width, pulse);
    }

    // 텍스처 크기 가져오기
    vec2 texel_size = 1.0 / TEXTURE_PIXEL_SIZE;

    // 8방향 샘플링으로 아웃라인 감지
    float center_alpha = albedo_tex.a;

    float neighbors[8];
    neighbors[0] = texture(texture_albedo, UV + vec2(-texel_size.x, -texel_size.y)).a;
    neighbors[1] = texture(texture_albedo, UV + vec2(0.0, -texel_size.y)).a;
    neighbors[2] = texture(texture_albedo, UV + vec2(texel_size.x, -texel_size.y)).a;
    neighbors[3] = texture(texture_albedo, UV + vec2(-texel_size.x, 0.0)).a;
    neighbors[4] = texture(texture_albedo, UV + vec2(texel_size.x, 0.0)).a;
    neighbors[5] = texture(texture_albedo, UV + vec2(-texel_size.x, texel_size.y)).a;
    neighbors[6] = texture(texture_albedo, UV + vec2(0.0, texel_size.y)).a;
    neighbors[7] = texture(texture_albedo, UV + vec2(texel_size.x, texel_size.y)).a;

    // 투명 픽셀 중 불투명 이웃이 있는 경우 = 아웃라인
    if (center_alpha < 0.5) {
        for (int i = 0; i < 8; i++) {
            if (neighbors[i] > 0.5) {
                outline = 1.0;
                break;
            }
        }

        // 거리 기반 페이드
        if (outline > 0.0) {
            // 더 정확한 거리를 위해 추가 샘플링
            float min_dist = 100.0;
            for (int x = -2; x <= 2; x++) {
                for (int y = -2; y <= 2; y++) {
                    if (x == 0 && y == 0) continue;
                    vec2 offset = vec2(float(x), float(y)) * texel_size;
                    float neighbor_alpha = texture(texture_albedo, UV + offset).a;
                    if (neighbor_alpha > 0.5) {
                        float dist = length(vec2(float(x), float(y)));
                        min_dist = min(min_dist, dist);
                    }
                }
            }

            if (min_dist < current_width) {
                float fade = 1.0 - (min_dist / current_width);
                outline = fade * outline_intensity;
            } else {
                outline = 0.0;
            }
        }
    }

    // 내부 글로우 (불투명 영역 내부의 가장자리)
    float inner_glow = 0.0;
    if (inner_glow_enabled && center_alpha > 0.5) {
        bool has_transparent_neighbor = false;
        for (int i = 0; i < 8; i++) {
            if (neighbors[i] < 0.5) {
                has_transparent_neighbor = true;
                break;
            }
        }

        if (has_transparent_neighbor) {
            inner_glow = inner_glow_intensity;
        }
    }

    // 외부 글로우 (블룸)
    float outer_glow = 0.0;
    if (outer_glow_enabled) {
        // 더 넓은 범위 샘플링
        float glow_accum = 0.0;
        int sample_count = 0;

        for (int x = -4; x <= 4; x++) {
            for (int y = -4; y <= 4; y++) {
                if (x == 0 && y == 0) continue;
                vec2 offset = vec2(float(x), float(y)) * texel_size * (outer_glow_radius / 8.0);
                float neighbor_alpha = texture(texture_albedo, UV + offset).a;
                if (neighbor_alpha > 0.5) {
                    float dist = length(vec2(float(x), float(y))) * (outer_glow_radius / 8.0);
                    glow_accum += 1.0 - (dist / outer_glow_radius);
                    sample_count++;
                }
            }
        }

        if (sample_count > 0) {
            outer_glow = (glow_accum / float(sample_count)) * outer_glow_intensity;
        }
    }

    // 최종 컬러 합성
    vec3 final_color = COLOR.rgb;

    // 아웃라인 추가
    if (outline > 0.0) {
        final_color = mix(final_color, outline_color.rgb, outline * outline_color.a);
    }

    // 내부 글로우 추가
    if (inner_glow > 0.0) {
        final_color = mix(final_color, inner_glow_color.rgb, inner_glow * inner_glow_color.a);
    }

    // 외부 글로우 추가 (가산 합성)
    if (outer_glow > 0.0) {
        final_color += outer_glow_color.rgb * outer_glow * outer_glow_color.a;
    }

    COLOR.rgb = final_color;
    COLOR.a = albedo_tex.a;
}