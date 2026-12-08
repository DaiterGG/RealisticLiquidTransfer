local Simulation = require("liquid_simulation")
local MaterialOverrides = require("liquid_materials")

local shaderPath = "shader.glsl"
local fieldShaderPath = "liquid_field.glsl"
local resolveShaderPath = "liquid_resolve.glsl"
local shader
local fieldShader
local resolveShader
local lastSource
local simulation
local densityCanvas
local opacityCanvas
local liquidWeightsCanvas
local liquidTopCanvas
local liquidAtlasColumns
local liquidAtlasRows
local densityCanvasWidth
local densityCanvasHeight
local liquidPalette
local liquidPaletteSignature
local selectedKind = 1
local reloadTimer = 0
local reloadInterval = 0.25
local paused = false
local shaderEnabled = true
local status = "Loading shader..."
local draggingControl
local fieldPixelsPerUnit = 0.5
local borderOpacityInfluence = 1
local neighborAlphaInfluence = 1
local colorLeakInfluence = 1
local alphaFalloffExponent = 4
local colorFalloffExponent = 4
local bubbleParameterDefinitions = {
    { key = "opacity", setting = "bubbleOpacity", label = "Bubble alpha", minimum = 0, maximum = 5, default = 0.283335, format = "%.0f%%", displayScale = 100 },
    { key = "rimWidth", setting = "bubbleRimWidth", label = "Rim width", minimum = 0, maximum = 5, default = 5, format = "%.1fx" },
    { key = "minSize", setting = "bubbleMinSize", label = "Smallest size", minimum = 1, maximum = 20, default = 3.216673, format = "%.1f px" },
    { key = "maxSize", setting = "bubbleMaxSize", label = "Largest size", minimum = 1, maximum = 40, default = 7.110013, format = "%.1f px" },
    { key = "riseSpeed", setting = "bubbleRiseSpeed", label = "Rise speed", minimum = 0, maximum = 5, default = 0.283335, format = "%.2f cyc/s" },
    { key = "sizeFalloff", setting = "bubbleSizeFalloff", label = "Size fade", minimum = 0, maximum = 5, default = 0.683335, format = "%.1fx" },
    { key = "opacityFalloff", setting = "bubbleOpacityFalloff", label = "Opacity fade", minimum = 0, maximum = 5, default = 5, format = "%.1fx" },
    { key = "disappearChance", setting = "bubbleDisappearChance", label = "Skip-cycle chance", minimum = 0, maximum = 1, default = 0.2, format = "%.0f%%", displayScale = 100 },
    { key = "coverageSoftness", setting = "bubbleCoverageSoftness", label = "Edge softness", minimum = 0.01, maximum = 0.95, default = 0.28, format = "%.2f" },
    { key = "lightAngle", setting = "bubbleLightAngle", label = "Light angle", minimum = -180, maximum = 180, default = -124.7, format = "%.0f deg" },
    { key = "lightElevation", setting = "bubbleLightElevation", label = "Light elevation", minimum = 0, maximum = 90, default = 45.4, format = "%.0f deg" },
    { key = "ambientLight", setting = "bubbleAmbientLight", label = "Ambient light", minimum = 0, maximum = 1, default = 0.3, format = "%.0f%%", displayScale = 100 },
    { key = "diffuseLight", setting = "bubbleDiffuseLight", label = "Diffuse strength", minimum = 0, maximum = 2, default = 0.7, format = "%.2f" },
    { key = "rimOuter", setting = "bubbleRimOuter", label = "Rim start", minimum = 0.5, maximum = 0.95, default = 0.94, format = "%.2f" },
    { key = "rimInner", setting = "bubbleRimInner", label = "Rim width end", minimum = 0, maximum = 1, default = 0.2, format = "%.2f" },
    { key = "rimEdge", setting = "bubbleRimEdge", label = "Rim edge", minimum = 0.96, maximum = 1, default = 0.96, format = "%.2f" },
    { key = "rimDarkening", setting = "bubbleRimDarkening", label = "Rim darkening", minimum = 0, maximum = 1, default = 0.55, format = "%.0f%%", displayScale = 100 },
}
local bubbleParameters = {}
for _, parameter in ipairs(bubbleParameterDefinitions) do
    bubbleParameters[parameter.key] = parameter.default
end
local activeControlTab = "liquid"
local bubbleMotionStates = setmetatable({}, { __mode = "k" })
local spinDropsActive = false
local spinStates = setmetatable({}, { __mode = "k" })
local spinAngularSpeed = 1.4
local activeLiquidDropdownSlot
local liquidDropdownScroll = 1
local settingsPath = "settings.txt"
local materialTextureCache = {}
local fallbackMaterialTexture
local mercuryParameterDefinitions = {
    { key = "motionStart", uniform = "mercuryMotionStart", label = "Motion deadzone", minimum = 0, maximum = 0.65, default = 0, format = "%.2f" },
    { key = "motionRange", uniform = "mercuryMotionRange", label = "Motion response", minimum = 0.02, maximum = 0.7, default = 0.7, format = "%.2f" },
    { key = "reflection", uniform = "mercuryReflection", label = "Reflection", minimum = 0, maximum = 1, default = 0, format = "%.0f%%", displayScale = 100 },
    { key = "edgeReflection", uniform = "mercuryEdgeReflection", label = "Edge highlight", minimum = 0, maximum = 1, default = 1, format = "%.0f%%", displayScale = 100 },
    { key = "blackLevel", uniform = "mercuryBlackLevel", label = "Black level", minimum = 0, maximum = 2, default = 1.324608, format = "%.2f" },
    { key = "blackRed", uniform = "mercuryBlackR", label = "Black color R", minimum = 0, maximum = 1, default = 0, format = "%.2f" },
    { key = "blackGreen", uniform = "mercuryBlackG", label = "Black color G", minimum = 0, maximum = 1, default = 0, format = "%.2f" },
    { key = "blackBlue", uniform = "mercuryBlackB", label = "Black color B", minimum = 0, maximum = 1, default = 0, format = "%.2f" },
    { key = "whiteLevel", uniform = "mercuryWhiteLevel", label = "White level", minimum = 0, maximum = 4, default = 0.806284, format = "%.2f" },
    { key = "whiteRed", uniform = "mercuryWhiteR", label = "White color R", minimum = 0, maximum = 1, default = 1, format = "%.2f" },
    { key = "whiteGreen", uniform = "mercuryWhiteG", label = "White color G", minimum = 0, maximum = 1, default = 1, format = "%.2f" },
    { key = "whiteBlue", uniform = "mercuryWhiteB", label = "White color B", minimum = 0, maximum = 1, default = 1, format = "%.2f" },
    { key = "cycleCount", uniform = "mercuryCycleCount", label = "Motion cycles", minimum = 1, maximum = 5, default = 2, format = "%.0f", step = 1 },
    { key = "cycleStrength", uniform = "mercuryCycleStrength", label = "Cycle strength", minimum = 0, maximum = 1, default = 0.240838, format = "%.0f%%", displayScale = 100 },
    { key = "cycleShape", uniform = "mercuryCycleShape", label = "Cycle shape", minimum = 0.25, maximum = 3, default = 0.732331, format = "%.2f" },
}
local mercuryParameters = {}

for _, parameter in ipairs(mercuryParameterDefinitions) do
    mercuryParameters[parameter.key] = parameter.default
end

local function clamp(value, minimum, maximum)
    return math.max(minimum, math.min(maximum, value))
end

local function createSolidTexture(color)
    local imageData = love.image.newImageData(1, 1)
    imageData:setPixel(0, 0, color[1], color[2], color[3], 1)
    local texture = love.graphics.newImage(imageData)
    texture:setWrap("repeat", "repeat")
    texture:setFilter("linear", "linear")
    return texture
end

local function getMaterialOverride(liquid)
    local cached = materialTextureCache[liquid.id]
    if cached then
        return cached
    end

    local override = MaterialOverrides[liquid.id] or {}
    local texture
    if override.color then
        texture = createSolidTexture(override.color)
    else
        local texturePath = override.path or ("material_textures/" .. liquid.id .. ".png")
        if love.filesystem.getInfo(texturePath, "file") then
            texture = love.graphics.newImage(texturePath)
            texture:setWrap("repeat", "repeat")
        end
    end

    cached = {
        texture = texture or fallbackMaterialTexture,
        enabled = texture ~= nil and 1 or 0,
        unlit = override.unlit and 1 or 0,
        metallic = override.metallic and 1 or 0,
        velocityDriven = override.velocityDriven and 1 or 0,
    }
    materialTextureCache[liquid.id] = cached
    return cached
end

local function readSliderSettings()
    if not love.filesystem.getInfo(settingsPath) then
        return {}
    end

    local contents, readError = love.filesystem.read(settingsPath)
    if not contents then
        error("Could not read slider settings: " .. tostring(readError))
    end

    local settings = {}
    for line in contents:gmatch("[^\r\n]+") do
        local key, textValue = line:match("^([%w_]+)=([%d%.]+)$")
        local value = tonumber(textValue)
        if key and value and value == value and value < math.huge then
            if key == "liquid_count" then
                settings[key] = math.max(1, math.floor(value))
            elseif key == "drop_count" then
                settings[key] = clamp(
                    math.floor(value),
                    0,
                    Simulation.maxDropCount
                )
            else
                settings[key] = clamp(value, 0, 1)
            end
        end
    end
    return settings
end

local function saveSliderSettings()
    if not simulation then
        return
    end

    local settings = {
        size = (simulation.dropRadius - 4) / 38,
        drop_count = #simulation.drops,
        borderOpacity = borderOpacityInfluence,
        neighborAlpha = neighborAlphaInfluence / 5,
        colorLeak = colorLeakInfluence / 5,
        alphaFalloff = alphaFalloffExponent / 20,
        colorFalloff = colorFalloffExponent / 20,
        liquid_count = #simulation.selectedLiquidIndices,
    }
    for _, parameter in ipairs(bubbleParameterDefinitions) do
        settings[parameter.setting] =
            (bubbleParameters[parameter.key] - parameter.minimum)
            / (parameter.maximum - parameter.minimum)
    end
    for kind, catalogIndex in ipairs(simulation.selectedLiquidIndices) do
        settings["liquid_" .. kind] = (catalogIndex - 1)
            / (#Simulation.liquidCatalog - 1)
    end

    for _, parameter in ipairs(mercuryParameterDefinitions) do
        settings["mercury_" .. parameter.key] =
            (mercuryParameters[parameter.key] - parameter.minimum)
            / (parameter.maximum - parameter.minimum)
    end

    local keys = {}
    for key in pairs(settings) do
        keys[#keys + 1] = key
    end
    table.sort(keys)

    local lines = {}
    for _, key in ipairs(keys) do
        local value = settings[key]
        if key ~= "liquid_count" and key ~= "drop_count" then
            value = clamp(value, 0, 1)
        end
        lines[#lines + 1] = key .. "=" .. string.format("%.6f", value)
    end

    local success, writeError = love.filesystem.write(settingsPath, table.concat(lines, "\n") .. "\n")
    if not success then
        print("[settings] Could not save slider settings: " .. tostring(writeError))
    end
end

local function tankBounds()
    local width, height = love.graphics.getDimensions()
    return {
        left = 32,
        top = 84,
        right = width - 32,
        bottom = height - 158,
    }
end

local function createSpinState(drop, bounds, index, dropCount)
    local centerX = (bounds.left + bounds.right) * 0.5
    local centerY = (bounds.top + bounds.bottom) * 0.5
    local radiusX = math.max(1, (bounds.right - bounds.left) * 0.5 - drop.radius)
    local radiusY = math.max(1, (bounds.bottom - bounds.top) * 0.5 - drop.radius)
    local normalizedX = (drop.x - centerX) / radiusX
    local normalizedY = (drop.y - centerY) / radiusY
    local orbitRadius = math.sqrt(
        normalizedX * normalizedX + normalizedY * normalizedY
    )
    local angle = math.atan2(normalizedY, normalizedX)

    if orbitRadius < 0.08 then
        angle = (index - 1) * math.pi * 2 / math.max(dropCount, 1)
    end

    return {
        angle = angle,
        orbitRadius = clamp(orbitRadius, 0.15, 0.9),
    }
end

local function toggleSpinDrops(bounds)
    spinDropsActive = not spinDropsActive
    spinStates = setmetatable({}, { __mode = "k" })

    if not spinDropsActive then
        return
    end

    local dropCount = #simulation.drops
    for index, drop in ipairs(simulation.drops) do
        spinStates[drop] = createSpinState(drop, bounds, index, dropCount)
    end
end

local function updateSpinningDrops(dt, bounds)
    local centerX = (bounds.left + bounds.right) * 0.5
    local centerY = (bounds.top + bounds.bottom) * 0.5
    local dropCount = #simulation.drops

    for index, drop in ipairs(simulation.drops) do
        local state = spinStates[drop]
        if not state then
            state = createSpinState(drop, bounds, index, dropCount)
            spinStates[drop] = state
        end

        state.angle = (state.angle + spinAngularSpeed * dt) % (math.pi * 2)

        local radiusX = math.max(1, (bounds.right - bounds.left) * 0.5 - drop.radius)
        local radiusY = math.max(1, (bounds.bottom - bounds.top) * 0.5 - drop.radius)
        local angleCos = math.cos(state.angle)
        local angleSin = math.sin(state.angle)
        local orbitX = radiusX * state.orbitRadius
        local orbitY = radiusY * state.orbitRadius

        drop.x = centerX + angleCos * orbitX
        drop.y = centerY + angleSin * orbitY
        drop.vx = -angleSin * orbitX * spinAngularSpeed
        drop.vy = angleCos * orbitY * spinAngularSpeed
    end
end

local function ensureLiquidCanvases(bounds, liquidCount)
    local width = math.max(1, math.ceil((bounds.right - bounds.left) * fieldPixelsPerUnit))
    local height = math.max(1, math.ceil((bounds.bottom - bounds.top) * fieldPixelsPerUnit))
    local tileCount = math.max(1, math.ceil(liquidCount / 3))
    local atlasColumns = math.max(
        1,
        math.ceil(math.sqrt(tileCount * height / width))
    )
    local atlasRows = math.ceil(tileCount / atlasColumns)
    if width == densityCanvasWidth
        and height == densityCanvasHeight
        and atlasColumns == liquidAtlasColumns
        and atlasRows == liquidAtlasRows
    then
        return atlasColumns, atlasRows
    end

    local newDensityCanvas = love.graphics.newCanvas(width, height, { format = "rgba16f" })
    local newOpacityCanvas = love.graphics.newCanvas(width, height, { format = "rgba16f" })
    local newLiquidWeightsCanvas = love.graphics.newCanvas(
        width * atlasColumns,
        height * atlasRows,
        { format = "rgba16f" }
    )
    local newLiquidTopCanvas = love.graphics.newCanvas(width, height, { format = "rgba16f" })
    newDensityCanvas:setFilter("linear", "linear")
    newOpacityCanvas:setFilter("linear", "linear")
    newLiquidWeightsCanvas:setFilter("linear", "linear")
    newLiquidTopCanvas:setFilter("nearest", "nearest")
    newDensityCanvas:setWrap("clamp", "clamp")
    newOpacityCanvas:setWrap("clamp", "clamp")
    newLiquidWeightsCanvas:setWrap("clamp", "clamp")
    newLiquidTopCanvas:setWrap("clamp", "clamp")

    if densityCanvas then
        densityCanvas:release()
        opacityCanvas:release()
        liquidWeightsCanvas:release()
        liquidTopCanvas:release()
    end

    densityCanvas = newDensityCanvas
    opacityCanvas = newOpacityCanvas
    liquidWeightsCanvas = newLiquidWeightsCanvas
    liquidTopCanvas = newLiquidTopCanvas
    liquidAtlasColumns = atlasColumns
    liquidAtlasRows = atlasRows
    densityCanvasWidth = width
    densityCanvasHeight = height
    return atlasColumns, atlasRows
end

local function renderLiquidFields(bounds)
    local atlasColumns, atlasRows = ensureLiquidCanvases(
        bounds,
        #simulation.types
    )
    local boundsWidth = bounds.right - bounds.left
    local boundsHeight = bounds.bottom - bounds.top
    local scaleX = (densityCanvasWidth - 1) / boundsWidth
    local scaleY = (densityCanvasHeight - 1) / boundsHeight

    love.graphics.push("all")
    love.graphics.setBlendMode("add", "premultiplied")
    love.graphics.setShader(fieldShader)
    love.graphics.setColor(1, 1, 1, 1)

    for mode = 0, 1 do
        local target = mode == 0 and densityCanvas or opacityCanvas
        love.graphics.setCanvas(target)
        love.graphics.clear(0, 0, 0, 0)
        fieldShader:send("fieldMode", mode)

        for _, drop in ipairs(simulation.drops) do
            local centerX = (drop.x - bounds.left) * scaleX
            local centerY = (drop.y - bounds.top) * scaleY
            local supportRadius = drop.radius * 2.2
            local velocityX = drop.vx
            local velocityY = drop.vy
            local speed = math.sqrt(velocityX * velocityX + velocityY * velocityY)
            local tailLength = drop.radius * 2.5 * clamp(speed / 600, 0, 1)
            local extent = supportRadius + tailLength

            fieldShader:send("center", { centerX, centerY })
            fieldShader:send("pixelScale", { scaleX, scaleY })
            fieldShader:send("velocity", { velocityX, velocityY })
            fieldShader:send("dropRadius", drop.radius)
            if mode == 1 then
                fieldShader:send("dropOpacity", drop.opacity)
            end
            love.graphics.rectangle(
                "fill",
                centerX - extent * scaleX,
                centerY - extent * scaleY,
                extent * 2 * scaleX,
                extent * 2 * scaleY
            )
        end
    end

    love.graphics.setCanvas(liquidWeightsCanvas)
    love.graphics.clear(0, 0, 0, 0)
    fieldShader:send("fieldMode", 2)
    fieldShader:send("pixelScale", { scaleX, scaleY })
    local dropsByKind = {}
    for _, drop in ipairs(simulation.drops) do
        local kindDrops = dropsByKind[drop.kind]
        if not kindDrops then
            kindDrops = {}
            dropsByKind[drop.kind] = kindDrops
        end
        kindDrops[#kindDrops + 1] = drop
    end
    for kind = 1, #simulation.types do
        local tileIndex = math.floor((kind - 1) / 3)
        local tileX = tileIndex % atlasColumns
        local tileY = math.floor(tileIndex / atlasColumns)
        local offsetX = tileX * densityCanvasWidth
        local offsetY = tileY * densityCanvasHeight
        fieldShader:send("dropChannel", (kind - 1) % 3)
        love.graphics.setScissor(
            offsetX,
            offsetY,
            densityCanvasWidth,
            densityCanvasHeight
        )

        for _, drop in ipairs(dropsByKind[kind] or {}) do
            local centerX = (drop.x - bounds.left) * scaleX + offsetX
            local centerY = (drop.y - bounds.top) * scaleY + offsetY
            local speed = math.sqrt(drop.vx * drop.vx + drop.vy * drop.vy)
            local extent = drop.radius * 2.2
                + drop.radius * 2.5 * clamp(speed / 600, 0, 1)

            fieldShader:send("center", { centerX, centerY })
            fieldShader:send("velocity", { drop.vx, drop.vy })
            fieldShader:send("dropRadius", drop.radius)
            fieldShader:send("dropOpacity", drop.opacity)
            fieldShader:send("borderOpacityInfluence", borderOpacityInfluence)
            love.graphics.rectangle(
                "fill",
                centerX - extent * scaleX,
                centerY - extent * scaleY,
                extent * 2 * scaleX,
                extent * 2 * scaleY
            )
        end
    end
    love.graphics.setScissor()

    love.graphics.setCanvas(liquidTopCanvas)
    love.graphics.clear(0, 0, 0, 0)
    love.graphics.setBlendMode("replace", "premultiplied")
    love.graphics.setShader(resolveShader)
    resolveShader:send("liquidWeights", liquidWeightsCanvas)
    resolveShader:send("liquidCount", #simulation.types)
    resolveShader:send("atlasGrid", { atlasColumns, atlasRows })
    resolveShader:send(
        "fieldTexelSize",
        { 1 / densityCanvasWidth, 1 / densityCanvasHeight }
    )
    resolveShader:send("fieldSize", { densityCanvasWidth, densityCanvasHeight })
    love.graphics.rectangle(
        "fill",
        0,
        0,
        densityCanvasWidth,
        densityCanvasHeight
    )

    love.graphics.setCanvas()
    love.graphics.pop()
end

local function renderDropBubbles()
    if not shader then
        return
    end

    local time = love.timer.getTime()
    love.graphics.push("all")
    love.graphics.setBlendMode("alpha", "alphamultiply")
    love.graphics.setShader(shader)
    shader:send("bubbleMode", 1)
    shader:send("bubbleOpacity", bubbleParameters.opacity)
    shader:send("bubbleRimWidth", bubbleParameters.rimWidth)
    shader:send("bubbleCoverageSoftness", bubbleParameters.coverageSoftness)
    shader:send("bubbleLightAngle", math.rad(bubbleParameters.lightAngle))
    shader:send("bubbleLightElevation", math.rad(bubbleParameters.lightElevation))
    shader:send("bubbleAmbientLight", bubbleParameters.ambientLight)
    shader:send("bubbleDiffuseLight", bubbleParameters.diffuseLight)
    shader:send("bubbleRimOuter", bubbleParameters.rimOuter)
    shader:send("bubbleRimInner", bubbleParameters.rimInner)
    shader:send("bubbleRimEdge", bubbleParameters.rimEdge)
    shader:send("bubbleRimDarkening", bubbleParameters.rimDarkening)

    for _, drop in ipairs(simulation.drops) do
        local state = bubbleMotionStates[drop]
        local cycleTime = time * bubbleParameters.riseSpeed
        if not state then
            state = {
                phase = love.math.random(),
                size = love.math.random(),
                cycle = 0,
                visible = true,
            }
            state.cycle = math.floor(cycleTime + state.phase)
            bubbleMotionStates[drop] = state
        else
            local cycle = math.floor(cycleTime + state.phase)
            if cycle ~= state.cycle then
                state.cycle = cycle
                state.visible = love.math.random() >= bubbleParameters.disappearChance
            end
        end

        if state.visible then
            local phase = (cycleTime + state.phase) % 1
            local distanceFromCenter = math.abs(phase - 0.5) * 2
            local sizeScale = 1 / (1 + bubbleParameters.sizeFalloff * distanceFromCenter)
            local opacityScale = 1 / (1 + bubbleParameters.opacityFalloff * distanceFromCenter)
            local maximumDiameter = math.min(bubbleParameters.maxSize, drop.radius * 2)
            local minimumDiameter = math.min(bubbleParameters.minSize, maximumDiameter)
            local diameter = (minimumDiameter + (maximumDiameter - minimumDiameter) * state.size)
                * sizeScale
            local radius = diameter * 0.5
            local travelRadius = math.max(drop.radius - radius, 0)
            local centerY = drop.y + (0.5 - phase) * 2 * travelRadius

            shader:send("bubbleCenter", { drop.x, centerY })
            shader:send("bubbleRadius", radius)
            shader:send("bubbleColor", drop.color)
            love.graphics.setColor(1, 1, 1, (1 - drop.opacity) * opacityScale)
            love.graphics.rectangle("fill", drop.x - radius, centerY - radius, diameter, diameter)
        end
    end

    shader:send("bubbleMode", 0)
    love.graphics.pop()
end

local function controlLayout()
    local height = love.graphics.getHeight()
    return {
        panelTop = height - 170,
        liquidTab = { x = 43, y = height - 161, width = 72 },
        bubbleTab = { x = 119, y = height - 161, width = 80 },
        mercuryTab = { x = 203, y = height - 161, width = 95 },
        size = { x = 130, y = height - 140, width = 100 },
        borderOpacity = { labelX = 285, x = 380, y = height - 140, width = 65 },
        alphaFalloff = { labelX = 495, x = 590, y = height - 140, width = 65 },
        colorFalloff = { labelX = 705, x = 800, y = height - 140, width = 65 },
        neighborAlpha = { labelX = 43, x = 150, y = height - 112, width = 140 },
        colorLeak = { labelX = 355, x = 445, y = height - 112, width = 180 },
        spawnInfo = { x = 150, y = height - 82 },
        dropCount = {
            labelX = 43,
            x = 150,
            y = height - 48,
            width = math.max(70, math.min(380, love.graphics.getWidth() - 250)),
        },
        spinButton = { x = 390, y = height - 170, width = 126, height = 18 },
    }
end

local function bubbleSliderEntries()
    local screenWidth = love.graphics.getWidth()
    local rowsPerColumn = math.ceil(#bubbleParameterDefinitions / 2)
    local columnWidth = (screenWidth - 96) * 0.5
    local sliderWidth = math.max(70, columnWidth - 170)
    local entries = {}

    for index, parameter in ipairs(bubbleParameterDefinitions) do
        local column = index <= rowsPerColumn and 1 or 2
        local row = column == 1
            and index - 1
            or index - rowsPerColumn - 1
        local labelX = column == 1 and 43 or screenWidth * 0.5 + 8
        entries[#entries + 1] = {
            kind = "bubble",
            key = parameter.key,
            parameter = parameter,
            slider = {
                x = labelX + 105,
                y = love.graphics.getHeight() - 144 + row * 15,
                width = sliderWidth,
            },
            labelX = labelX,
        }
    end

    return entries
end

local function mercurySliderEntries(layout)
    local screenWidth = love.graphics.getWidth()
    local rowsPerColumn = math.ceil(#mercuryParameterDefinitions / 2)
    local columnWidth = (screenWidth - 96) * 0.5
    local sliderWidth = math.max(70, columnWidth - 170)
    local entries = {}

    for index, parameter in ipairs(mercuryParameterDefinitions) do
        local column = index <= rowsPerColumn and 1 or 2
        local row = column == 1
            and index - 1
            or index - rowsPerColumn - 1
        local labelX = column == 1 and 43 or screenWidth * 0.5 + 8
        entries[#entries + 1] = {
            kind = "mercury",
            key = parameter.key,
            parameter = parameter,
            slider = {
                x = labelX + 105,
                y = layout.panelTop + 30 + row * 17,
                width = sliderWidth,
            },
            labelX = labelX,
        }
    end

    return entries
end

local function liquidDropdownLayout()
    local screenWidth, screenHeight = love.graphics.getDimensions()
    local visibleRows = math.min(12, #Simulation.liquidCatalog)
    local rowHeight = 24
    local width = math.min(560, screenWidth - 48)
    local height = 48 + visibleRows * rowHeight
    return {
        x = (screenWidth - width) * 0.5,
        y = (screenHeight - height) * 0.5,
        width = width,
        height = height,
        rowHeight = rowHeight,
        visibleRows = visibleRows,
        listTop = (screenHeight - height) * 0.5 + 42,
    }
end

local function openLiquidDropdown(slot)
    activeLiquidDropdownSlot = slot
    local popup = liquidDropdownLayout()
    local selectedIndex = simulation.selectedLiquidIndices[slot]
    liquidDropdownScroll = clamp(
        selectedIndex - math.floor(popup.visibleRows * 0.5),
        1,
        math.max(1, #Simulation.liquidCatalog - popup.visibleRows + 1)
    )
end

local function updateLiquidPalette()
    local signatureParts = {}
    local materials = {}
    for kind, liquid in ipairs(simulation.types) do
        local material = getMaterialOverride(liquid)
        materials[kind] = material
        signatureParts[kind] = string.format(
            "%s:%.6f:%.6f:%.6f:%.6f:%d:%d:%d",
            liquid.id,
            liquid.color[1],
            liquid.color[2],
            liquid.color[3],
            liquid.opacity,
            material.metallic,
            material.unlit,
            material.velocityDriven
        )
    end

    local signature = table.concat(signatureParts, "|")
    if signature == liquidPaletteSignature then
        return
    end

    local imageData = love.image.newImageData(#simulation.types, 2)
    for kind, liquid in ipairs(simulation.types) do
        local material = materials[kind]
        imageData:setPixel(
            kind - 1,
            0,
            liquid.color[1],
            liquid.color[2],
            liquid.color[3],
            liquid.opacity
        )
        imageData:setPixel(
            kind - 1,
            1,
            material.metallic,
            material.unlit,
            material.velocityDriven,
            1
        )
    end

    local newPalette = love.graphics.newImage(imageData)
    newPalette:setFilter("nearest", "nearest")
    newPalette:setWrap("clamp", "clamp")
    if liquidPalette then
        liquidPalette:release()
    end
    liquidPalette = newPalette
    liquidPaletteSignature = signature
end

local function loadFieldShader()
    local source, readError = love.filesystem.read(fieldShaderPath)
    if not source then
        error("Could not read liquid field shader: " .. tostring(readError))
    end

    local ok, result = pcall(love.graphics.newShader, source)
    if not ok then
        error("Could not compile liquid field shader: " .. tostring(result))
    end
    fieldShader = result
end

local function loadResolveShader()
    local source, readError = love.filesystem.read(resolveShaderPath)
    if not source then
        error("Could not read liquid resolve shader: " .. tostring(readError))
    end

    local ok, result = pcall(love.graphics.newShader, source)
    if not ok then
        error("Could not compile liquid resolve shader: " .. tostring(result))
    end
    resolveShader = result
end

local function sliderValue(slider, x)
    return clamp((x - slider.x) / slider.width, 0, 1)
end

local function setControlValue(control, x)
    local value = sliderValue(control.slider, x)
    if control.kind == "mercury" then
        local parameter = control.parameter
        local parameterValue =
            parameter.minimum + value * (parameter.maximum - parameter.minimum)
        if parameter.step then
            parameterValue = math.floor(parameterValue / parameter.step + 0.5)
                * parameter.step
        end
        mercuryParameters[control.key] = parameterValue
    elseif control.kind == "bubble" then
        local parameter = control.parameter
        local parameterValue =
            parameter.minimum + value * (parameter.maximum - parameter.minimum)
        if parameter.key == "minSize" then
            parameterValue = math.min(parameterValue, bubbleParameters.maxSize)
        elseif parameter.key == "maxSize" then
            parameterValue = math.max(parameterValue, bubbleParameters.minSize)
        end
        bubbleParameters[parameter.key] = parameterValue
    elseif control.kind == "size" then
        simulation:setDropRadius(4 + value * 38)
    elseif control.kind == "dropCount" then
        simulation:setDropCount(value * value * Simulation.maxDropCount)
    elseif control.kind == "borderOpacity" then
        borderOpacityInfluence = value
    elseif control.kind == "neighborAlpha" then
        neighborAlphaInfluence = value * 5
    elseif control.kind == "colorLeak" then
        colorLeakInfluence = value * 5
    elseif control.kind == "alphaFalloff" then
        alphaFalloffExponent = value * 20
    elseif control.kind == "colorFalloff" then
        colorFalloffExponent = value * 20
    end
end

local function drawSlider(slider, value, color)
    love.graphics.setColor(0.24, 0.31, 0.36, 1)
    love.graphics.rectangle("fill", slider.x, slider.y - 3, slider.width, 6, 3, 3)

    love.graphics.setColor(color[1], color[2], color[3], 0.95)
    love.graphics.rectangle(
        "fill",
        slider.x,
        slider.y - 3,
        slider.width * value,
        6,
        3,
        3
    )

    local thumbX = slider.x + value * slider.width
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.circle("fill", thumbX, slider.y, 5)
    love.graphics.setColor(0.04, 0.08, 0.11, 1)
    love.graphics.circle("line", thumbX, slider.y, 5)
end

local function controlAt(x, y)
    local layout = controlLayout()
    if activeControlTab == "bubble" then
        for _, entry in ipairs(bubbleSliderEntries()) do
            if math.abs(y - entry.slider.y) <= 8
                and x >= entry.slider.x - 6
                and x <= entry.slider.x + entry.slider.width + 6
            then
                return entry
            end
        end
        return nil
    end
    if activeControlTab == "mercury" then
        for _, entry in ipairs(mercurySliderEntries(layout)) do
            if math.abs(y - entry.slider.y) <= 8
                and x >= entry.slider.x - 6
                and x <= entry.slider.x + entry.slider.width + 6
            then
                return entry
            end
        end
        return nil
    end
    local sizeSlider = {
        x = layout.size.x,
        y = layout.size.y,
        width = layout.size.width,
    }
    if math.abs(y - sizeSlider.y) <= 11 and x >= sizeSlider.x - 6 and x <= sizeSlider.x + sizeSlider.width + 6 then
        return { kind = "size", slider = sizeSlider }
    end

    local borderOpacitySlider = layout.borderOpacity
    if math.abs(y - borderOpacitySlider.y) <= 11
        and x >= borderOpacitySlider.x - 6
        and x <= borderOpacitySlider.x + borderOpacitySlider.width + 6
    then
        return { kind = "borderOpacity", slider = borderOpacitySlider }
    end

    local alphaFalloffSlider = layout.alphaFalloff
    if math.abs(y - alphaFalloffSlider.y) <= 11
        and x >= alphaFalloffSlider.x - 6
        and x <= alphaFalloffSlider.x + alphaFalloffSlider.width + 6
    then
        return { kind = "alphaFalloff", slider = alphaFalloffSlider }
    end

    local colorFalloffSlider = layout.colorFalloff
    if math.abs(y - colorFalloffSlider.y) <= 11
        and x >= colorFalloffSlider.x - 6
        and x <= colorFalloffSlider.x + colorFalloffSlider.width + 6
    then
        return { kind = "colorFalloff", slider = colorFalloffSlider }
    end

    local neighborAlphaSlider = layout.neighborAlpha
    if math.abs(y - neighborAlphaSlider.y) <= 11
        and x >= neighborAlphaSlider.x - 6
        and x <= neighborAlphaSlider.x + neighborAlphaSlider.width + 6
    then
        return { kind = "neighborAlpha", slider = neighborAlphaSlider }
    end

    local colorLeakSlider = layout.colorLeak
    if math.abs(y - colorLeakSlider.y) <= 11
        and x >= colorLeakSlider.x - 6
        and x <= colorLeakSlider.x + colorLeakSlider.width + 6
    then
        return { kind = "colorLeak", slider = colorLeakSlider }
    end

    local dropCountSlider = layout.dropCount
    if math.abs(y - dropCountSlider.y) <= 11
        and x >= dropCountSlider.x - 6
        and x <= dropCountSlider.x + dropCountSlider.width + 6
    then
        return { kind = "dropCount", slider = dropCountSlider }
    end

end

local function drawLiquidDropdown()
    if not activeLiquidDropdownSlot then
        return
    end

    local screenWidth, screenHeight = love.graphics.getDimensions()
    local popup = liquidDropdownLayout()
    local selectedIndex = simulation.selectedLiquidIndices[activeLiquidDropdownSlot]
    love.graphics.setColor(0, 0, 0, 0.68)
    love.graphics.rectangle("fill", 0, 0, screenWidth, screenHeight)
    love.graphics.setColor(0.035, 0.045, 0.05, 0.99)
    love.graphics.rectangle("fill", popup.x, popup.y, popup.width, popup.height, 7, 7)
    love.graphics.setColor(0.38, 0.56, 0.64, 1)
    love.graphics.rectangle("line", popup.x, popup.y, popup.width, popup.height, 7, 7)
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print(
        "Choose liquid to spawn  |  scroll to browse",
        popup.x + 14,
        popup.y + 13
    )

    local maximumScroll = math.max(1, #Simulation.liquidCatalog - popup.visibleRows + 1)
    liquidDropdownScroll = math.floor(clamp(liquidDropdownScroll, 1, maximumScroll))
    for row = 1, popup.visibleRows do
        local catalogIndex = liquidDropdownScroll + row - 1
        local liquid = Simulation.liquidCatalog[catalogIndex]
        local rowY = popup.listTop + (row - 1) * popup.rowHeight
        if catalogIndex == selectedIndex then
            love.graphics.setColor(0.18, 0.34, 0.4, 1)
            love.graphics.rectangle(
                "fill",
                popup.x + 6,
                rowY,
                popup.width - 12,
                popup.rowHeight,
                3,
                3
            )
        end
        love.graphics.setColor(liquid.color[1], liquid.color[2], liquid.color[3], 1)
        love.graphics.rectangle("fill", popup.x + 14, rowY + 6, 12, 12, 2, 2)
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(liquid.name, popup.x + 36, rowY + 4)
        love.graphics.setColor(0.78, 0.84, 0.88, 1)
        love.graphics.print(
            string.format("Density %.2f   Alpha %.0f%%", liquid.density, liquid.opacity * 100),
            popup.x + popup.width - 190,
            rowY + 4
        )
    end
end

local function reloadShader()
    local source, readError = love.filesystem.read(shaderPath)
    if not source then
        status = "Could not read shader: " .. tostring(readError)
        print("[shader] " .. status)
        return false
    end

    lastSource = source

    local ok, result = pcall(love.graphics.newShader, source)
    if not ok then
        status = "Compile failed; keeping last working shader"
        print("[shader] " .. status .. ": " .. tostring(result))
        return false
    end

    shader = result
    status = "Shader loaded"
    print("[shader] " .. status)
    return true
end

function love.load()
    love.graphics.setBackgroundColor(0, 0, 0, 1)
    love.math.setRandomSeed(os.time())
    fallbackMaterialTexture = createSolidTexture({ 1, 1, 1 })
    local savedSettings = readSliderSettings()
    for _, parameter in ipairs(mercuryParameterDefinitions) do
        local normalized = savedSettings["mercury_" .. parameter.key]
        if normalized then
            mercuryParameters[parameter.key] =
                parameter.minimum
                + normalized * (parameter.maximum - parameter.minimum)
        end
    end
    local defaultSize = (Simulation.defaultDropRadius - 4) / 38
    Simulation.defaultDropRadius = 4 + (savedSettings.size or defaultSize) * 38
    borderOpacityInfluence = savedSettings.borderOpacity or borderOpacityInfluence
    neighborAlphaInfluence = (savedSettings.neighborAlpha or 0.2) * 5
    colorLeakInfluence = (savedSettings.colorLeak or 0.2) * 5
    alphaFalloffExponent = (savedSettings.alphaFalloff or 0.2) * 20
    colorFalloffExponent = (savedSettings.colorFalloff or 0.2) * 20
    for _, parameter in ipairs(bubbleParameterDefinitions) do
        local normalized = savedSettings[parameter.setting]
        if normalized == nil then
            normalized = (parameter.default - parameter.minimum)
                / (parameter.maximum - parameter.minimum)
        end
        bubbleParameters[parameter.key] =
            parameter.minimum
            + normalized * (parameter.maximum - parameter.minimum)
    end
    local selectedLiquidIndices = {}
    local liquidCount = math.max(
        1,
        math.min(
            Simulation.maxLiquidTypes,
            math.floor(savedSettings.liquid_count or #Simulation.defaultLiquidIndices)
        )
    )
    for kind = 1, liquidCount do
        local normalizedIndex = savedSettings["liquid_" .. kind]
        selectedLiquidIndices[kind] = normalizedIndex
            and 1 + math.floor(normalizedIndex * (#Simulation.liquidCatalog - 1) + 0.5)
            or Simulation.defaultLiquidIndices[(kind - 1) % #Simulation.defaultLiquidIndices + 1]
    end
    simulation = Simulation.new(
        tankBounds(),
        selectedLiquidIndices,
        savedSettings.drop_count
    )
    loadFieldShader()
    loadResolveShader()
    reloadShader()
    if not shader then
        error(status)
    end
    saveSliderSettings()
end

function love.update(dt)
    reloadTimer = reloadTimer + dt

    if reloadTimer >= reloadInterval then
        reloadTimer = 0
        local source = love.filesystem.read(shaderPath)
        if source and source ~= lastSource then
            reloadShader()
        end
    end

    simulation:setBounds(tankBounds())
    if not paused then
        if spinDropsActive then
            updateSpinningDrops(dt, tankBounds())
        else
            simulation:update(dt)
        end
    end
end

function love.draw()
    local bounds = tankBounds()
    local counts = simulation:countByType()
    local types = simulation.types

    love.graphics.setColor(0, 0, 0, 1)
    love.graphics.rectangle(
        "fill",
        bounds.left,
        bounds.top,
        bounds.right - bounds.left,
        bounds.bottom - bounds.top
    )
    love.graphics.setLineWidth(2)
    love.graphics.setColor(0.56, 0.76, 0.84, 0.95)
    love.graphics.rectangle(
        "line",
        bounds.left,
        bounds.top,
        bounds.right - bounds.left,
        bounds.bottom - bounds.top
    )

    if shaderEnabled then
        updateLiquidPalette()
        renderLiquidFields(bounds)
    else
        for _, drop in ipairs(simulation.drops) do
            love.graphics.setColor(
                drop.color[1],
                drop.color[2],
                drop.color[3],
                drop.opacity
            )
            love.graphics.circle("fill", drop.x, drop.y, drop.radius)
            love.graphics.setColor(1, 1, 1, drop.opacity)
            love.graphics.circle("line", drop.x, drop.y, drop.radius)
        end
    end

    if shaderEnabled and shader then
        shader:send("densityField", densityCanvas)
        shader:send("opacityField", opacityCanvas)
        shader:send("liquidTopField", liquidTopCanvas)
        shader:send("liquidWeights", liquidWeightsCanvas)
        shader:send("liquidPalette", liquidPalette)
        shader:send("liquidCount", #types)
        shader:send("atlasGrid", { liquidAtlasColumns, liquidAtlasRows })
        shader:send("tankOrigin", { bounds.left, bounds.top })
        shader:send(
            "tankSize",
            { bounds.right - bounds.left, bounds.bottom - bounds.top }
        )
        shader:send(
            "fieldTexelSize",
            { 1 / densityCanvasWidth, 1 / densityCanvasHeight }
        )
        for _, parameter in ipairs(mercuryParameterDefinitions) do
            shader:send(parameter.uniform, mercuryParameters[parameter.key])
        end
        shader:send("neighborAlphaInfluence", neighborAlphaInfluence)
        shader:send("colorLeakInfluence", colorLeakInfluence)
        shader:send("alphaFalloffExponent", alphaFalloffExponent)
        shader:send("colorFalloffExponent", colorFalloffExponent)
        shader:send("bubbleMode", 0)
        love.graphics.setBlendMode("alpha", "alphamultiply")
        love.graphics.setShader(shader)
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.rectangle(
            "fill",
            bounds.left,
            bounds.top,
            bounds.right - bounds.left,
            bounds.bottom - bounds.top
        )
        love.graphics.setShader()
    end

    renderDropBubbles()

    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print("LIQUID SANDBOX  |  " .. #simulation.drops .. " drops", 34, 12)
    love.graphics.setColor(0.16, 0.18, 0.2, 1)
    love.graphics.rectangle("fill", 270, 12, 16, 16, 2, 2)
    love.graphics.setColor(0.78, 0.84, 0.86, 1)
    love.graphics.rectangle("line", 270, 12, 16, 16, 2, 2)
    if shaderEnabled then
        love.graphics.setColor(0.5, 0.95, 0.65, 1)
        love.graphics.line(273, 20, 277, 24, 284, 15)
    end
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print("Surface shader", 294, 12)

    local selectedLiquid = types[selectedKind]
    love.graphics.setColor(0.08, 0.12, 0.14, 0.96)
    love.graphics.rectangle("fill", 34, 36, 445, 27, 4, 4)
    love.graphics.setColor(0.38, 0.56, 0.64, 0.9)
    love.graphics.rectangle("line", 34, 36, 445, 27, 4, 4)
    love.graphics.setColor(0.34, 0.4, 0.44, 1)
    love.graphics.circle("fill", 41, 50, 6)
    love.graphics.setColor(
        selectedLiquid.color[1],
        selectedLiquid.color[2],
        selectedLiquid.color[3],
        selectedLiquid.opacity
    )
    love.graphics.circle("fill", 41, 50, 5)
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print(
        string.format(
            "Spawn liquid: %s  |  Density %.2f  |  %d drops  v",
            selectedLiquid.name,
            selectedLiquid.density,
            counts[selectedKind]
        ),
        56,
        42
    )

    love.graphics.setColor(1, 1, 1, 0.9)
    love.graphics.print(
        "Click liquid box to choose spawn liquid  |  Click tank to spawn  |  1-9 select  |  [ ] cycle  |  +/- add/remove slot",
        34,
        64
    )

    local layout = controlLayout()
    love.graphics.setColor(0.035, 0.035, 0.035, 0.98)
    love.graphics.rectangle(
        "fill",
        32,
        layout.panelTop,
        love.graphics.getWidth() - 64,
        160,
        7,
        7
    )
    love.graphics.setColor(0.38, 0.56, 0.64, 0.9)
    love.graphics.rectangle(
        "line",
        32,
        layout.panelTop,
        love.graphics.getWidth() - 64,
        160,
        7,
        7
    )

    local function drawTab(tab, label, active)
        if active then
            love.graphics.setColor(0.18, 0.34, 0.4, 1)
        else
            love.graphics.setColor(0.1, 0.13, 0.15, 1)
        end
        love.graphics.rectangle("fill", tab.x, tab.y - 9, tab.width, 18, 4, 4)
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(label, tab.x + 10, tab.y - 7)
    end
    drawTab(layout.liquidTab, "Liquid", activeControlTab == "liquid")
    drawTab(layout.bubbleTab, "Bubble", activeControlTab == "bubble")
    drawTab(layout.mercuryTab, "Mercury", activeControlTab == "mercury")
    love.graphics.setColor(
        spinDropsActive and 0.22 or 0.1,
        spinDropsActive and 0.38 or 0.13,
        spinDropsActive and 0.34 or 0.15,
        1
    )
    love.graphics.rectangle(
        "fill",
        layout.spinButton.x,
        layout.spinButton.y,
        layout.spinButton.width,
        layout.spinButton.height,
        4,
        4
    )
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.printf(
        spinDropsActive and "Stop spinning" or "Spin drops",
        layout.spinButton.x,
        layout.spinButton.y + 2,
        layout.spinButton.width,
        "center"
    )

    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print("Drop radius", 43, layout.size.y - 7)
    local radiusValue = (simulation.dropRadius - 4) / 38
    drawSlider(layout.size, radiusValue, { 0.82, 0.91, 0.95 })
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print(string.format("%.1f px", simulation.dropRadius), 238, layout.size.y - 7)

    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print("Opacity edge", layout.borderOpacity.labelX, layout.borderOpacity.y - 7)
    drawSlider(layout.borderOpacity, borderOpacityInfluence, { 0.6, 0.75, 0.9 })
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print(
        string.format("%.0f%%", borderOpacityInfluence * 100),
        layout.borderOpacity.x + layout.borderOpacity.width + 8,
        layout.borderOpacity.y - 7
    )

    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print("Alpha falloff", layout.alphaFalloff.labelX, layout.alphaFalloff.y - 7)
    drawSlider(layout.alphaFalloff, alphaFalloffExponent / 20, { 0.6, 0.75, 0.9 })
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print(
        string.format("%.1fx", alphaFalloffExponent),
        layout.alphaFalloff.x + layout.alphaFalloff.width + 8,
        layout.alphaFalloff.y - 7
    )

    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print("Color falloff", layout.colorFalloff.labelX, layout.colorFalloff.y - 7)
    drawSlider(layout.colorFalloff, colorFalloffExponent / 20, { 0.75, 0.62, 0.9 })
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print(
        string.format("%.1fx", colorFalloffExponent),
        layout.colorFalloff.x + layout.colorFalloff.width + 8,
        layout.colorFalloff.y - 7
    )

    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print("Neighbor alpha", layout.neighborAlpha.labelX, layout.neighborAlpha.y - 7)
    drawSlider(layout.neighborAlpha, neighborAlphaInfluence / 5, { 0.6, 0.75, 0.9 })
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print(
        string.format("%.0f%%", neighborAlphaInfluence * 20),
        layout.neighborAlpha.x + layout.neighborAlpha.width + 8,
        layout.neighborAlpha.y - 7
    )

    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print("Color leak", layout.colorLeak.labelX, layout.colorLeak.y - 7)
    drawSlider(layout.colorLeak, colorLeakInfluence / 5, { 0.75, 0.62, 0.9 })
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print(
        string.format("%.0f%%", colorLeakInfluence * 20),
        layout.colorLeak.x + layout.colorLeak.width + 8,
        layout.colorLeak.y - 7
    )

    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print("Drops in field", layout.dropCount.labelX, layout.dropCount.y - 7)
    drawSlider(
        layout.dropCount,
        math.sqrt(#simulation.drops / Simulation.maxDropCount),
        { 0.42, 0.82, 0.66 }
    )
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print(
        string.format("%d / %d", #simulation.drops, Simulation.maxDropCount),
        layout.dropCount.x + layout.dropCount.width + 8,
        layout.dropCount.y - 7
    )

    local liquid = selectedLiquid
    local rowY = layout.spawnInfo.y
    love.graphics.setColor(1, 1, 1, 1)
    love.graphics.print("Selected spawn:", 43, rowY - 7)
    love.graphics.setColor(liquid.color[1], liquid.color[2], liquid.color[3], 1)
    love.graphics.circle("fill", layout.spawnInfo.x + 6, rowY, 6)
    love.graphics.setColor(1, 1, 1, 0.9)
    love.graphics.print(
        string.format("%s  |  Slot %d/%d", liquid.name, selectedKind, #types),
        layout.spawnInfo.x + 20,
        rowY - 7
    )
    love.graphics.setColor(1, 1, 1, 0.8)
    love.graphics.print(
        string.format("Density %.2f", liquid.density),
        layout.spawnInfo.x + 300,
        rowY - 7
    )
    love.graphics.print(
        string.format("Alpha %.0f%%", liquid.opacity * 100),
        layout.spawnInfo.x + 420,
        rowY - 7
    )
    if activeControlTab == "bubble" then
        love.graphics.setColor(0.035, 0.035, 0.035, 0.98)
        love.graphics.rectangle(
            "fill",
            33,
            layout.panelTop + 22,
            love.graphics.getWidth() - 66,
            137,
            4,
            4
        )
        for _, entry in ipairs(bubbleSliderEntries()) do
            local parameter = entry.parameter
            local value = bubbleParameters[parameter.key]
            local normalized = (value - parameter.minimum)
                / (parameter.maximum - parameter.minimum)
            local displayValue = value * (parameter.displayScale or 1)
            love.graphics.setColor(1, 1, 1, 1)
            love.graphics.print(parameter.label, entry.labelX, entry.slider.y - 7)
            drawSlider(entry.slider, normalized, { 0.6, 0.82, 0.95 })
            love.graphics.setColor(1, 1, 1, 1)
            love.graphics.print(
                string.format(parameter.format, displayValue),
                entry.slider.x + entry.slider.width + 8,
                entry.slider.y - 7
            )
        end
    end
    if activeControlTab == "mercury" then
        love.graphics.setColor(0.035, 0.035, 0.035, 0.98)
        love.graphics.rectangle(
            "fill",
            33,
            layout.panelTop + 22,
            love.graphics.getWidth() - 66,
            137,
            4,
            4
        )

        for _, entry in ipairs(mercurySliderEntries(layout)) do
            local parameter = entry.parameter
            local value = mercuryParameters[parameter.key]
            local normalized = (value - parameter.minimum)
                / (parameter.maximum - parameter.minimum)
            love.graphics.setColor(1, 1, 1, 1)
            love.graphics.print(
                parameter.label,
                entry.labelX,
                entry.slider.y - 7
            )
            drawSlider(entry.slider, normalized, { 0.8, 0.72, 0.42 })
            love.graphics.setColor(1, 1, 1, 1)
            love.graphics.print(
                string.format(
                    parameter.format,
                    value * (parameter.displayScale or 1)
                ),
                entry.slider.x + entry.slider.width + 8,
                entry.slider.y - 7
            )
        end
    end
    love.graphics.setColor(1, 1, 1, 1)
    local pauseText = paused and "PAUSED" or "RUNNING"
    love.graphics.printf(
        pauseText .. "  |  " .. status,
        420,
        12,
        love.graphics.getWidth() - 454,
        "right"
    )
    drawLiquidDropdown()
end

function love.keypressed(key)
    if key == "r" then
        reloadShader()
    elseif tonumber(key) and tonumber(key) >= 1 and tonumber(key) <= #simulation.types then
        selectedKind = tonumber(key)
    elseif key == "[" then
        selectedKind = (selectedKind - 2) % #simulation.types + 1
    elseif key == "]" then
        selectedKind = selectedKind % #simulation.types + 1
    elseif key == "=" or key == "+" or key == "kp+" then
        local newKind = simulation:addTypeLiquid()
        if newKind then
            selectedKind = newKind
            saveSliderSettings()
        else
            status = "Maximum of 3 liquid slots reached"
        end
    elseif key == "-" or key == "kp-" then
        if simulation:removeTypeLiquid(selectedKind) then
            selectedKind = math.min(selectedKind, #simulation.types)
            saveSliderSettings()
        end
    elseif key == "space" then
        paused = not paused
    elseif key == "backspace" then
        simulation:reset(tankBounds())
    elseif key == "escape" then
        love.event.quit()
    end
end

function love.mousepressed(x, y, button)
    if button == 1 and activeLiquidDropdownSlot then
        local popup = liquidDropdownLayout()
        local firstRow = popup.listTop
        local lastRow = firstRow + popup.visibleRows * popup.rowHeight
        if x >= popup.x and x <= popup.x + popup.width and y >= firstRow and y < lastRow then
            local row = math.floor((y - firstRow) / popup.rowHeight)
            local catalogIndex = liquidDropdownScroll + row
            if Simulation.liquidCatalog[catalogIndex] then
                local existingSlot
                for kind, selectedIndex in ipairs(simulation.selectedLiquidIndices) do
                    if selectedIndex == catalogIndex then
                        existingSlot = kind
                        break
                    end
                end

                local changed = false
                if existingSlot then
                    selectedKind = existingSlot
                    changed = true
                else
                    local newSlot = simulation:addTypeLiquid(catalogIndex)
                    if newSlot then
                        selectedKind = newSlot
                        changed = true
                    else
                        status = "Maximum of 3 liquid slots reached"
                    end
                end
                if changed then
                    saveSliderSettings()
                end
            end
        end
        activeLiquidDropdownSlot = nil
        return
    end

    if button == 1 and x >= 34 and x <= 479 and y >= 36 and y <= 63 then
        openLiquidDropdown(selectedKind)
        return
    end

    if button == 1 and x >= 264 and x <= 440 and y >= 8 and y <= 34 then
        shaderEnabled = not shaderEnabled
        return
    end

    if button == 1 then
        local layout = controlLayout()
        if x >= layout.spinButton.x
            and x <= layout.spinButton.x + layout.spinButton.width
            and y >= layout.spinButton.y
            and y <= layout.spinButton.y + layout.spinButton.height
        then
            toggleSpinDrops(tankBounds())
            return
        end

        if math.abs(y - layout.liquidTab.y) <= 10
            and x >= layout.liquidTab.x
            and x <= layout.liquidTab.x + layout.liquidTab.width
        then
            activeControlTab = "liquid"
            return
        elseif math.abs(y - layout.bubbleTab.y) <= 10
            and x >= layout.bubbleTab.x
            and x <= layout.bubbleTab.x + layout.bubbleTab.width
        then
            activeControlTab = "bubble"
            return
        elseif math.abs(y - layout.mercuryTab.y) <= 10
            and x >= layout.mercuryTab.x
            and x <= layout.mercuryTab.x + layout.mercuryTab.width
        then
            activeControlTab = "mercury"
            return
        end

        local control = controlAt(x, y)
        if control then
            draggingControl = control
            if control.group then
                selectedKind = control.group
            end
            setControlValue(control, x)
            return
        end
    end

    local bounds = tankBounds()
    if button == 1 and x >= bounds.left and x <= bounds.right and y >= bounds.top and y <= bounds.bottom then
        simulation:addDrop(selectedKind, x, y)
    end
end

function love.mousemoved(x)
    if draggingControl then
        setControlValue(draggingControl, x)
    end
end

function love.wheelmoved(_, y)
    if activeLiquidDropdownSlot then
        local popup = liquidDropdownLayout()
        liquidDropdownScroll = clamp(
            math.floor(liquidDropdownScroll - y * 3 + 0.5),
            1,
            math.max(1, #Simulation.liquidCatalog - popup.visibleRows + 1)
        )
    end
end

function love.mousereleased()
    draggingControl = nil
    saveSliderSettings()
end

function love.quit()
    saveSliderSettings()
end
