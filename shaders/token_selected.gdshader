// Marks the selected token: a soft glow around its edge that gently pulses, and a slight brightness lift.
shader_type canvas_item;

uniform vec4 glow_color : source_color = vec4(1.0, 0.9, 0.55, 1.0);
uniform float width = 16.0;   // glow width in texture pixels
uniform float lift = 0.12;    // how much brighter the token itself gets

void fragment() {
	vec4 c = texture(TEXTURE, UV);
	vec2 step_uv = TEXTURE_PIXEL_SIZE * width;
	float around = 0.0;
	for (int i = 0; i < 16; i++) {
		float a = 6.2831853 * float(i) / 16.0;
		around = max(around, texture(TEXTURE, UV + vec2(cos(a), sin(a)) * step_uv).a);
		around = max(around, texture(TEXTURE, UV + vec2(cos(a), sin(a)) * step_uv * 0.5).a);
	}
	float pulse = 0.7 + 0.3 * sin(TIME * 3.0);
	float glow = clamp(around - c.a, 0.0, 1.0) * pulse;
	vec3 lifted = c.rgb + lift * (vec3(1.0) - c.rgb);
	COLOR = vec4(mix(glow_color.rgb, lifted, c.a), max(c.a, glow * glow_color.a));
}
