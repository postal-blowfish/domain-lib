// Grid lines that invert the brightness of whatever is underneath, so they show on light and dark art.
// Pure inversion leaves mid-greys unchanged, so the result is also pushed toward black on light ground
// and toward white on dark ground.
shader_type canvas_item;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform float opacity : hint_range(0.0, 1.0) = 0.45;
uniform float push : hint_range(0.0, 1.0) = 0.45;

void fragment() {
	vec3 under = texture(screen_tex, SCREEN_UV).rgb;
	float lum = dot(under, vec3(0.299, 0.587, 0.114));
	vec3 inverted = vec3(1.0) - under;
	vec3 target = lum > 0.5 ? vec3(0.0) : vec3(1.0);
	COLOR = vec4(mix(inverted, target, push), opacity);
}
