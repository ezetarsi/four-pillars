# VFX

Partículas y VFX Graph.

## Marcas en el piso

`Markers/` tiene los dibujos del objetivo y de la zona donde va a caer una habilidad. Son máscaras para `Assets/Shaders/GroundDecal.shader`: el rojo queda quieto, el verde gira para un lado y el azul para el otro. El color sale del material. El shader lee la profundidad de la cámara, así que necesita **Depth Texture** en el asset de URP.
