local Simulation = require("liquid_simulation")
local MaterialOverrides = require("liquid_materials")

local shaderPath = "shader.glsl"
local fieldShaderPath = "liquid_field.glsl"
local shader
local fieldShader
local lastSource
local simulation
local densityCanvas
local colorCanvas
local opacityCanvas
local densityCanvasWidth
local densityCanvasHeight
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
local bubbleOpacity = 0.283335
local bubbleRimWidth = 5
local bubbleMinSize = 3.216673
local bubbleMaxSize = 7.110013
local bubbleRiseSpeed = 0.283335
local bubbleSizeFalloff = 0.683335
local bubbleOpacityFalloff = 5
local activeControlTab = "liquid"
local densitySwapMinimumSpeed = 60
local densitySwapMaximumSpeed = 300
local DENSITY_SWAP_MINIMUM_SPEED = 60
local DENSITY_SWAP_MAXIMUM_SPEED = 300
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
            settings[key] = clamp(value, 0, 1)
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
        borderOpacity = borderOpacityInfluence,
        neighborAlpha = neighborAlphaInfluence / 5,
        colorLeak = colorLeakInfluence / 5,
        alphaFalloff = alphaFalloffExponent / 20,
        colorFalloff = colorFalloffExponent / 20,
        bubbleOpacity = bubbleOpacity / 5,
        bubbleRimWidth = bubbleRimWidth / 5,
        bubbleMinSize = (bubbleMinSize - 1) / 19,
        bubbleMaxSize = (bubbleMaxSize - 1) / 39,
        bubbleRiseSpeed = bubbleRiseSpeed / 5,
        bubbleSizeFalloff = bubbleSizeFalloff / 5,
        bubbleOpacityFalloff = bubbleOpacityFalloff / 5,
        liquid_1 = (simulation.selectedLiquidIndices[1] - 1)
            / (#Simulation.liquidCatalog - 1),
        liquid_2 = (simulation.selectedLiquidIndices[2] - 1)
            / (#Simulation.liquidCatalog - 1),
        liquid_3 = (simulation.selectedLiquidIndices[3] - 1)
            / (#Simulation.liquidCatalog - 1),
        densitySwapMinimumSpeed = (densitySwapMinimumSpeed - DENSITY_SWAP_MINIMUM_SPEED)
            / (DENSITY_SWAP_MAXIMUM_SPEED - DENSITY_SWAP_MINIMUM_SPEED),
        densitySwapMaximumSpeed = (densitySwapMaximumSpeed - DENSITY_SWAP_MINIMUM_SPEED)
            / (DENSITY_SWAP_MAXIMUM_SPEED - DENSITY_SWAP_MINIMUM_SPEED),
    }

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
        lines[#lines + 1] = key .. "=" .. string.format("%.6f", clamp(settings[key], 0, 1))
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
        drop.densitySwapProgress = -1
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
        drop.densitySwapProgress = -1
    end
end

local function ensureLiquidCanvases(bounds)
    local width = math.max(1, math.ceil((bounds.right - bounds.left) * fieldPixelsPerUnit))
    local height = math.max(1, math.ceil((bounds.bottom - bounds.top) * fieldPixelsPerUnit))
    if width == densityCanvasWidth and height == densityCanvasHeight then
        return
    end

    local newDensityCanvas = love.graphics.newCanvas(width, height, { format = "rgba16f" })
    local newColorCanvas = love.graphics.newCanvas(width, height, { format = "rgba16f" })
    local newOpacityCanvas = love.graphics.newCanvas(width, height, { format = "rgba16f" })
    newDensityCanvas:setFilter("linear", "linear")
    newColorCanvas:setFilter("linear", "linear")
    newOpacityCanvas:setFilter("linear", "linear")
    newDensityCanvas:setWrap("clamp", "clamp")
    newColorCanvas:setWrap("clamp", "clamp")
    newOpacityCanvas:setWrap("clamp", "clamp")

    if densityCanvas then
        densityCanvas:release()
        colorCanvas:release()
        opacityCanvas:release()
    end

    densityCanvas = newDensityCanvas
    colorCanvas = newColorCanvas
    opacityCanvas = newOpacityCanvas
    densityCanvasWidth = width
    densityCanvasHeight = height
end

local function renderLiquidFields(bounds)
    ensureLiquidCanvases(bounds)
    local boundsWidth = bounds.right - bounds.left
    local boundsHeight = bounds.bottom - bounds.top
    local scaleX = (densityCanvasWidth - 1) / boundsWidth
    local scaleY = (densityCanvasHeight - 1) / boundsHeight

    love.graphics.push("all")
    love.graphics.setBlendMode("add", "premultiplied")
    love.graphics.setShader(fieldShader)
    love.graphics.setColor(1, 1, 1, 1)

    for mode = 0, 2 do
        local target = mode == 0 and densityCanvas
            or mode == 1 and colorCanvas
            or opacityCanvas
        love.graphics.setCanvas(target)
        love.graphics.clear(0, 0, 0, 0)
        fieldShader:send("fieldMode", mode)

        for _, drop in ipairs(simulation.drops) do
            local visualX, visualY = simulation:getVisualPosition(drop)
            local centerX = (visualX - bounds.left) * scaleX
            local centerY = (visualY - bounds.top) * scaleY
            local supportRadius = drop.radius * 2.2
            local transitioning = drop.densitySwapProgress
                and drop.densitySwapProgress >= 0
            local velocityX = transitioning and 0 or drop.vx
            local velocityY = transitioning and 0 or drop.vy
            local speed = math.sqrt(velocityX * velocityX + velocityY * velocityY)
            local tailLength = drop.radius * 2.5 * clamp(speed / 600, 0, 1)
            local extent = supportRadius + tailLength

            fieldShader:send("center", { centerX, centerY })
            fieldShader:send("pixelScale", { scaleX, scaleY })
            fieldShader:send("velocity", { velocityX, velocityY })
            fieldShader:send("dropOpacity", drop.opacity)
            fieldShader:send("dropGroup", drop.kind - 1)
            fieldShader:send("borderOpacityInfluence", borderOpacityInfluence)
            fieldShader:send("dropRadius", drop.radius)
            love.graphics.rectangle(
                "fill",
                centerX - extent * scaleX,
                centerY - extent * scaleY,
                extent * 2 * scaleX,
                extent * 2 * scaleY
            )
        end
    end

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
    shader:send("bubbleOpacity", bubbleOpacity)
    shader:send("bubbleRimWidth", bubbleRimWidth)

    for _, drop in ipairs(simulation.drops) do
        local state = bubbleMotionStates[drop]
        if not state then
            state = { phase = love.math.random(), size = love.math.random() }
            bubbleMotionStates[drop] = state
        end

        local phase = (time * bubbleRiseSpeed + state.phase) % 1
        local distanceFromCenter = math.abs(phase - 0.5) * 2
        local sizeScale = 1 / (1 + bubbleSizeFalloff * distanceFromCenter)
        local opacityScale = 1 / (1 + bubbleOpacityFalloff * distanceFromCenter)
        local maximumDiameter = math.min(bubbleMaxSize, drop.radius * 2)
        local minimumDiameter = math.min(bubbleMinSize, maximumDiameter)
        local diameter = (minimumDiameter + (maximumDiameter - minimumDiameter) * state.size)
            * sizeScale
        local radius = diameter * 0.5
        local travelRadius = math.max(drop.radius - radius, 0)
        local visualX, visualY = simulation:getVisualPosition(drop)
        local centerY = visualY + (0.5 - phase) * 2 * travelRadius

        shader:send("bubbleCenter", { visualX, centerY })
        shader:send("bubbleRadius", radius)
        shader:send("bubbleColor", drop.color)
        love.graphics.setColor(1, 1, 1, (1 - drop.opacity) * opacityScale)
        love.graphics.rectangle("fill", visualX - radius, centerY - radius, diameter, diameter)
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
        swapsTab = { x = 303, y = height - 161, width = 78 },
        size = { x = 130, y = height - 140, width = 100 },
        borderOpacity = { labelX = 285, x = 380, y = height - 140, width = 65 },
        alphaFalloff = { labelX = 495, x = 590, y = height - 140, width = 65 },
        colorFalloff = { labelX = 705, x = 800, y = height - 140, width = 65 },
        neighborAlpha = { labelX = 43, x = 150, y = height - 112, width = 140 },
        colorLeak = { labelX = 355, x = 445, y = height - 112, width = 180 },
        liquidSelector = { x = 150, width = 380 },
        bubbleOpacity = { labelX = 43, x = 150, y = height - 140, width = 300 },
        bubbleRimWidth = { labelX = 43, x = 150, y = height - 121, width = 300 },
        bubbleMinSize = { labelX = 43, x = 150, y = height - 102, width = 300 },
        bubbleMaxSize = { labelX = 43, x = 150, y = height - 83, width = 300 },
        bubbleRiseSpeed = { labelX = 43, x = 150, y = height - 64, width = 300 },
        bubbleSizeFalloff = { labelX = 43, x = 150, y = height - 45, width = 300 },
        bubbleOpacityFalloff = { labelX = 43, x = 150, y = height - 26, width = 300 },
        spinButton = { x = 390, y = height - 170, width = 126, height = 18 },
        densitySwapMinimumSpeed = { labelX = 43, x = 190, y = height - 106, width = 300 },
        densitySwapMaximumSpeed = { labelX = 43, x = 190, y = height - 68, width = 300 },
        groupStartY = height - 82,
        groupStep = 25,
    }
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
    elseif control.kind == "densitySwapMinimumSpeed" then
        densitySwapMinimumSpeed = DENSITY_SWAP_MINIMUM_SPEED
            + value * (DENSITY_SWAP_MAXIMUM_SPEED - DENSITY_SWAP_MINIMUM_SPEED)
        densitySwapMaximumSpeed = math.max(
            densitySwapMaximumSpeed,
            densitySwapMinimumSpeed
        )
        simulation:setDensitySwapSpeeds(
            densitySwapMinimumSpeed,
            densitySwapMaximumSpeed
        )
    elseif control.kind == "densitySwapMaximumSpeed" then
        densitySwapMaximumSpeed = math.max(
            densitySwapMinimumSpeed,
            DENSITY_SWAP_MINIMUM_SPEED
                + value * (DENSITY_SWAP_MAXIMUM_SPEED - DENSITY_SWAP_MINIMUM_SPEED)
        )
        simulation:setDensitySwapSpeeds(
            densitySwapMinimumSpeed,
            densitySwapMaximumSpeed
        )
    elseif control.kind == "size" then
        simulation:setDropRadius(4 + value * 38)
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
    elseif control.kind == "bubbleOpacity" then
        bubbleOpacity = value * 5
    elseif control.kind == "bubbleRimWidth" then
        bubbleRimWidth = value * 5
    elseif control.kind == "bubbleMinSize" then
        bubbleMinSize = math.min(1 + value * 19, bubbleMaxSize)
    elseif control.kind == "bubbleMaxSize" then
        bubbleMaxSize = math.max(1 + value * 39, bubbleMinSize)
    elseif control.kind == "bubbleRiseSpeed" then
        bubbleRiseSpeed = value * 5
    elseif control.kind == "bubbleSizeFalloff" then
        bubbleSizeFalloff = value * 5
    elseif control.kind == "bubbleOpacityFalloff" then
        bubbleOpacityFalloff = value * 5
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
        local bubbleSliders = {
            { kind = "bubbleOpacity", slider = layout.bubbleOpacity },
            { kind = "bubbleRimWidth", slider = layout.bubbleRimWidth },
            { kind = "bubbleMinSize", slider = layout.bubbleMinSize },
            { kind = "bubbleMaxSize", slider = layout.bubbleMaxSize },
            { kind = "bubbleRiseSpeed", slider = layout.bubbleRiseSpeed },
            { kind = "bubbleSizeFalloff", slider = layout.bubbleSizeFalloff },
            { kind = "bubbleOpacityFalloff", slider = layout.bubbleOpacityFalloff },
        }
        for _, entry in ipairs(bubbleSliders) do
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
    if activeControlTab == "swaps" then
        local swapSliders = {
            { kind = "densitySwapMinimumSpeed", slider = layout.densitySwapMinimumSpeed },
            { kind = "densitySwapMaximumSpeed", slider = layout.densitySwapMaximumSpeed },
        }
        for _, entry in ipairs(swapSliders) do
            if math.abs(y - entry.slider.y) <= 11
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

    for group = 1, 3 do
        local rowY = layout.groupStartY + (group - 1) * layout.groupStep
        local selector = {
            x = layout.liquidSelector.x,
            y = rowY,
            width = layout.liquidSelector.width,
        }
        if math.abs(y - rowY) <= 11
            and x >= selector.x - 6
            and x <= selector.x + selector.width + 6
        then
            return { kind = "liquidSelector", group = group }
        end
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
        "Choose liquid for Drop " .. activeLiquidDropdownSlot .. "  |  scroll to browse",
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
    densitySwapMinimumSpeed = DENSITY_SWAP_MINIMUM_SPEED
        + (savedSettings.densitySwapMinimumSpeed or 0)
            * (DENSITY_SWAP_MAXIMUM_SPEED - DENSITY_SWAP_MINIMUM_SPEED)
    densitySwapMaximumSpeed = math.max(
        densitySwapMinimumSpeed,
        DENSITY_SWAP_MINIMUM_SPEED
            + (savedSettings.densitySwapMaximumSpeed or 1)
                * (DENSITY_SWAP_MAXIMUM_SPEED - DENSITY_SWAP_MINIMUM_SPEED)
    )
    borderOpacityInfluence = savedSettings.borderOpacity or borderOpacityInfluence
    neighborAlphaInfluence = (savedSettings.neighborAlpha or 0.2) * 5
    colorLeakInfluence = (savedSettings.colorLeak or 0.2) * 5
    alphaFalloffExponent = (savedSettings.alphaFalloff or 0.2) * 20
    colorFalloffExponent = (savedSettings.colorFalloff or 0.2) * 20
    bubbleOpacity = (savedSettings.bubbleOpacity or 0.056667) * 5
    bubbleRimWidth = (savedSettings.bubbleRimWidth or 1) * 5
    bubbleMinSize = 1 + (savedSettings.bubbleMinSize or 0.116667) * 19
    bubbleMaxSize = 1 + (savedSettings.bubbleMaxSize or 0.156667) * 39
    bubbleRiseSpeed = (savedSettings.bubbleRiseSpeed or 0.056667) * 5
    bubbleSizeFalloff = (savedSettings.bubbleSizeFalloff or 0.136667) * 5
    bubbleOpacityFalloff = (savedSettings.bubbleOpacityFalloff or 1) * 5
    local selectedLiquidIndices = {}
    for kind = 1, 3 do
        local normalizedIndex = savedSettings["liquid_" .. kind]
        selectedLiquidIndices[kind] = normalizedIndex
            and 1 + math.floor(normalizedIndex * (#Simulation.liquidCatalog - 1) + 0.5)
            or Simulation.defaultLiquidIndices[kind]
    end
    simulation = Simulation.new(tankBounds(), selectedLiquidIndices)
    simulation:setDensitySwapSpeeds(
        densitySwapMinimumSpeed,
        densitySwapMaximumSpeed
    )
    loadFieldShader()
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
        renderLiquidFields(bounds)
    else
        for _, drop in ipairs(simulation.drops) do
            local visualX, visualY = simulation:getVisualPosition(drop)
            love.graphics.setColor(
                drop.color[1],
                drop.color[2],
                drop.color[3],
                drop.opacity
            )
            love.graphics.circle("fill", visualX, visualY, drop.radius)
            love.graphics.setColor(1, 1, 1, drop.opacity)
            love.graphics.circle("line", visualX, visualY, drop.radius)
        end
    end

    if shaderEnabled and shader then
        shader:send("densityField", densityCanvas)
        shader:send("colorField", colorCanvas)
        shader:send("opacityField", opacityCanvas)
        shader:send("tankOrigin", { bounds.left, bounds.top })
        shader:send(
            "tankSize",
            { bounds.right - bounds.left, bounds.bottom - bounds.top }
        )
        shader:send(
            "fieldTexelSize",
            { 1 / densityCanvasWidth, 1 / densityCanvasHeight }
        )
        shader:send("lightColor", simulation.types[1].color)
        shader:send("mediumColor", simulation.types[2].color)
        shader:send("heavyColor", simulation.types[3].color)
        shader:send("lightOpacity", simulation.types[1].opacity)
        shader:send("mediumOpacity", simulation.types[2].opacity)
        shader:send("heavyOpacity", simulation.types[3].opacity)
        local lightOverride = getMaterialOverride(simulation.types[1])
        local mediumOverride = getMaterialOverride(simulation.types[2])
        local heavyOverride = getMaterialOverride(simulation.types[3])
        shader:send("lightTexture", lightOverride.texture)
        shader:send("mediumTexture", mediumOverride.texture)
        shader:send("heavyTexture", heavyOverride.texture)
        shader:send("lightTextureEnabled", lightOverride.enabled)
        shader:send("mediumTextureEnabled", mediumOverride.enabled)
        shader:send("heavyTextureEnabled", heavyOverride.enabled)
        shader:send("lightUnlit", lightOverride.unlit)
        shader:send("mediumUnlit", mediumOverride.unlit)
        shader:send("heavyUnlit", heavyOverride.unlit)
        shader:send("lightVelocityDriven", lightOverride.velocityDriven)
        shader:send("mediumVelocityDriven", mediumOverride.velocityDriven)
        shader:send("heavyVelocityDriven", heavyOverride.velocityDriven)
        shader:send("lightMaterial", lightOverride.metallic)
        shader:send("mediumMaterial", mediumOverride.metallic)
        shader:send("heavyMaterial", heavyOverride.metallic)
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

    for kind, liquid in ipairs(types) do
        local x = 36 + (kind - 1) * 185
        if selectedKind == kind then
            love.graphics.setColor(1, 1, 1, 0.18)
            love.graphics.rectangle("fill", x - 5, 37, 174, 27, 4, 4)
        end
        love.graphics.setColor(0.34, 0.4, 0.44, 1)
        love.graphics.circle("fill", x + 5, 50, 6)
        love.graphics.setColor(
            liquid.color[1],
            liquid.color[2],
            liquid.color[3],
            liquid.opacity
        )
        love.graphics.circle("fill", x + 5, 50, 5)
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            string.format("%s  %.2fx  (%d)", liquid.name, liquid.density, counts[kind]),
            x + 16,
            42
        )
    end

    love.graphics.setColor(1, 1, 1, 0.9)
    love.graphics.print(
        "1-3 select  |  click tank adds a drop  |  Space pause  |  Backspace reset  |  R reload shader",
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
    drawTab(layout.swapsTab, "Swaps", activeControlTab == "swaps")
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

    for kind, liquid in ipairs(types) do
        local rowY = layout.groupStartY + (kind - 1) * layout.groupStep
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print("Drop " .. kind, 43, rowY - 7)
        love.graphics.setColor(0.12, 0.16, 0.18, 1)
        love.graphics.rectangle(
            "fill",
            layout.liquidSelector.x,
            rowY - 10,
            layout.liquidSelector.width,
            20,
            3,
            3
        )
        love.graphics.setColor(liquid.color[1], liquid.color[2], liquid.color[3], 1)
        love.graphics.rectangle("fill", layout.liquidSelector.x + 5, rowY - 6, 12, 12, 2, 2)
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(liquid.name, layout.liquidSelector.x + 25, rowY - 7)
        love.graphics.setColor(0.7, 0.78, 0.82, 1)
        love.graphics.print("v", layout.liquidSelector.x + layout.liquidSelector.width - 15, rowY - 7)
        love.graphics.setColor(1, 1, 1, 0.8)
        love.graphics.print(
            string.format("Density %.2f", liquid.density),
            layout.liquidSelector.x + layout.liquidSelector.width + 18,
            rowY - 7
        )
        love.graphics.print(
            string.format("Alpha %.0f%%", liquid.opacity * 100),
            layout.liquidSelector.x + layout.liquidSelector.width + 135,
            rowY - 7
        )
    end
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

        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print("Bubble alpha", layout.bubbleOpacity.labelX, layout.bubbleOpacity.y - 7)
        drawSlider(layout.bubbleOpacity, bubbleOpacity / 5, { 0.6, 0.82, 0.95 })
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            string.format("%.0f%%", bubbleOpacity * 100),
            layout.bubbleOpacity.x + layout.bubbleOpacity.width + 8,
            layout.bubbleOpacity.y - 7
        )

        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print("Bubble rim width", layout.bubbleRimWidth.labelX, layout.bubbleRimWidth.y - 7)
        drawSlider(layout.bubbleRimWidth, bubbleRimWidth / 5, { 0.6, 0.82, 0.95 })
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            string.format("%.1fx", bubbleRimWidth),
            layout.bubbleRimWidth.x + layout.bubbleRimWidth.width + 8,
            layout.bubbleRimWidth.y - 7
        )

        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print("Smallest size", layout.bubbleMinSize.labelX, layout.bubbleMinSize.y - 7)
        drawSlider(layout.bubbleMinSize, (bubbleMinSize - 1) / 19, { 0.6, 0.82, 0.95 })
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            string.format("%.1f px", bubbleMinSize),
            layout.bubbleMinSize.x + layout.bubbleMinSize.width + 8,
            layout.bubbleMinSize.y - 7
        )

        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print("Largest size", layout.bubbleMaxSize.labelX, layout.bubbleMaxSize.y - 7)
        drawSlider(layout.bubbleMaxSize, (bubbleMaxSize - 1) / 39, { 0.6, 0.82, 0.95 })
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            string.format("%.1f px", bubbleMaxSize),
            layout.bubbleMaxSize.x + layout.bubbleMaxSize.width + 8,
            layout.bubbleMaxSize.y - 7
        )

        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print("Rise speed", layout.bubbleRiseSpeed.labelX, layout.bubbleRiseSpeed.y - 7)
        drawSlider(layout.bubbleRiseSpeed, bubbleRiseSpeed / 5, { 0.6, 0.82, 0.95 })
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            string.format("%.2f cyc/s", bubbleRiseSpeed),
            layout.bubbleRiseSpeed.x + layout.bubbleRiseSpeed.width + 8,
            layout.bubbleRiseSpeed.y - 7
        )

        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print("Size fade", layout.bubbleSizeFalloff.labelX, layout.bubbleSizeFalloff.y - 7)
        drawSlider(layout.bubbleSizeFalloff, bubbleSizeFalloff / 5, { 0.6, 0.82, 0.95 })
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            string.format("%.1fx", bubbleSizeFalloff),
            layout.bubbleSizeFalloff.x + layout.bubbleSizeFalloff.width + 8,
            layout.bubbleSizeFalloff.y - 7
        )

        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            "Opacity fade",
            layout.bubbleOpacityFalloff.labelX,
            layout.bubbleOpacityFalloff.y - 7
        )
        drawSlider(layout.bubbleOpacityFalloff, bubbleOpacityFalloff / 5, { 0.6, 0.82, 0.95 })
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            string.format("%.1fx", bubbleOpacityFalloff),
            layout.bubbleOpacityFalloff.x + layout.bubbleOpacityFalloff.width + 8,
            layout.bubbleOpacityFalloff.y - 7
        )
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
    if activeControlTab == "swaps" then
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
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            "Minimum swap speed",
            layout.densitySwapMinimumSpeed.labelX,
            layout.densitySwapMinimumSpeed.y - 7
        )
        drawSlider(
            layout.densitySwapMinimumSpeed,
            (densitySwapMinimumSpeed - DENSITY_SWAP_MINIMUM_SPEED)
                / (DENSITY_SWAP_MAXIMUM_SPEED - DENSITY_SWAP_MINIMUM_SPEED),
            { 0.66, 0.82, 0.72 }
        )
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            string.format("%.0f px/s", densitySwapMinimumSpeed),
            layout.densitySwapMinimumSpeed.x + layout.densitySwapMinimumSpeed.width + 8,
            layout.densitySwapMinimumSpeed.y - 7
        )
        love.graphics.print(
            "Maximum swap speed",
            layout.densitySwapMaximumSpeed.labelX,
            layout.densitySwapMaximumSpeed.y - 7
        )
        drawSlider(
            layout.densitySwapMaximumSpeed,
            (densitySwapMaximumSpeed - DENSITY_SWAP_MINIMUM_SPEED)
                / (DENSITY_SWAP_MAXIMUM_SPEED - DENSITY_SWAP_MINIMUM_SPEED),
            { 0.66, 0.82, 0.72 }
        )
        love.graphics.setColor(1, 1, 1, 1)
        love.graphics.print(
            string.format("%.0f px/s", densitySwapMaximumSpeed),
            layout.densitySwapMaximumSpeed.x + layout.densitySwapMaximumSpeed.width + 8,
            layout.densitySwapMaximumSpeed.y - 7
        )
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
    elseif key == "1" or key == "2" or key == "3" then
        selectedKind = tonumber(key)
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
                simulation:setTypeLiquid(activeLiquidDropdownSlot, catalogIndex)
                saveSliderSettings()
            end
        end
        activeLiquidDropdownSlot = nil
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
        elseif math.abs(y - layout.swapsTab.y) <= 10
            and x >= layout.swapsTab.x
            and x <= layout.swapsTab.x + layout.swapsTab.width
        then
            activeControlTab = "swaps"
            return
        end

        local control = controlAt(x, y)
        if control then
            if control.kind == "liquidSelector" then
                selectedKind = control.group
                activeLiquidDropdownSlot = control.group
                local popup = liquidDropdownLayout()
                liquidDropdownScroll = clamp(
                    simulation.selectedLiquidIndices[control.group]
                        - math.floor(popup.visibleRows * 0.5),
                    1,
                    math.max(1, #Simulation.liquidCatalog - popup.visibleRows + 1)
                )
                return
            end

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
