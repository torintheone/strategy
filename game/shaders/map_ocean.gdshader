// Океан внутри контура проекции: светлее у экватора, темнее к полюсам и краям, без полос на градиенте.
// Вдоль берегов — мягкий ореол: издали в три ступени, как на печатных картах, вблизи — плавная отмель.
shader_type canvas_item;

uniform vec4 center_color : source_color = vec4(0.83, 0.89, 0.91, 1.0);
uniform vec4 edge_color : source_color = vec4(0.74, 0.83, 0.86, 1.0);
uniform vec4 coast_color : source_color = vec4(0.43, 0.6, 0.64, 0.36);
uniform sampler2D coast : filter_linear, repeat_disable; // расстояние до берега, 1 — max_distance (CoastField)
uniform float max_distance = 96.0;
uniform float zoom = 1.0;
uniform vec2 half_size = vec2(4096.0, 1995.0);

varying vec2 world;

void vertex() {
	world = VERTEX;
}

void fragment() {
	vec2 p = world / half_size;
	float r = length(vec2(p.x * 0.75, p.y * 1.1));
	vec3 col = mix(center_color.rgb, edge_color.rgb, smoothstep(0.15, 1.05, r));
	float d = texture(coast, p * 0.5 + 0.5).r * max_distance;
	// Ореол — 13 точек экрана, но не уже 9 единиц карты: мельче картинка расстояний уже не различает.
	float t = d / max(13.0 / zoom, 9.0);
	float glow = 0.25 * (1.0 - smoothstep(0.85, 1.0, t)) + 0.3 * (1.0 - smoothstep(0.5, 0.65, t)) + 0.45 * (1.0 - smoothstep(0.15, 0.35, t));
	// Вблизи полоса становится широкой — вместо ступеней плавный переход, как отмель.
	float shelf = 1.0 - smoothstep(0.0, 1.0, t);
	glow = mix(glow, shelf, smoothstep(1.0, 2.5, 9.0 * zoom / 13.0));
	col = mix(col, coast_color.rgb, coast_color.a * glow);
	float n = fract(sin(dot(FRAGCOORD.xy, vec2(12.9898, 78.233))) * 43758.5453);
	col += (n - 0.5) / 255.0 * 2.0;
	COLOR = vec4(col, 1.0);
}
