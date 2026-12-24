out vec2 vUV; void main(){ vUV=vec2((gl_VertexID<<1)&2, gl_VertexID&2); gl_Position=vec4(vUV*2.-1.,0.,1.); }
