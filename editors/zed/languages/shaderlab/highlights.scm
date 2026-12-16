(comment) @comment

(string) @string

(number) @number

(identifier) @variable

[
  "Shader"
  "Properties"
  "SubShader"
  "Pass"
  "Tags"
  "Name"
  "LOD"
  "UsePass"
  "GrabPass"
  "PackageRequirements"
  "CustomEditor"
  "CustomEditorForRenderPipeline"
  "Fallback"
  "Dependency"
  "Stencil"
] @keyword

[
  "HLSLPROGRAM"
  "HLSLINCLUDE"
  "ENDHLSL"
  "CGPROGRAM"
  "CGINCLUDE"
  "ENDCG"
  "GLSLPROGRAM"
  "ENDGLSL"
] @keyword

(fallback
  "Off" @constant)

(shader
  name: (string) @string)

(name
  (string) @string)

(use_pass
  (string) @string)

(command_name) @function

(stencil_field) @property

(render_state
  argument: (identifier) @constant)

(legacy_command
  argument: (identifier) @constant)

(stencil_operation
  value: (identifier) @constant)

(legacy_block
  (identifier) @constant)

(property
  name: (identifier) @property)

(property_reference
  name: (identifier) @property)

(property_type) @type

(property_type
  (identifier) @type)

[
  "Range"
  "Vector"
] @type

(attribute
  name: (identifier) @attribute)

(attribute_arguments) @variable.parameter

(tag
  key: (string) @property)

(dependency
  key: (string) @property)

(package_requirement
  package: (string) @string)

[
  "{"
  "}"
  "("
  ")"
  "["
  "]"
] @punctuation.bracket

[
  ","
  ":"
] @punctuation.delimiter

[
  "="
  "*"
  "+"
] @operator
