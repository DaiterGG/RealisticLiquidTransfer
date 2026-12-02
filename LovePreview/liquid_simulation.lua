local Simulation = {}
Simulation.__index = Simulation

Simulation.liquidCatalog = require("liquid_catalog")

local DROP_COUNT = 198
local GRAVITY = 430
local FIXED_STEP = 1 / 60
local DENSITY_SWAP_MINIMUM_SPEED = 60
local DENSITY_SWAP_MAXIMUM_SPEED = 300
local DENSITY_SWAP_FULL_SPEED_DIFFERENCE = 0.5
local DENSITY_SWAP_COMPARISON_TOLERANCE = 0.005
local DENSITY_SWAP_CANDIDATE_BUDGET = 96
local DENSITY_SWAP_REFERENCE_RADIUS = 30

Simulation.defaultDropRadius = 30

local liquidIndexById = {}
for index, liquid in ipairs(Simulation.liquidCatalog) do
    liquidIndexById[liquid.id] = index
end
Simulation.defaultLiquidIndices = {
    liquidIndexById.alcohol,
    liquidIndexById.water,
    liquidIndexById.mercury,
}

local function clamp(value, minimum, maximum)
    return math.max(minimum, math.min(maximum, value))
end

function Simulation.new(bounds, selectedLiquidIndices)
    local self = setmetatable({
        bounds = bounds,
        drops = {},
        accumulator = 0,
        dropRadius = Simulation.defaultDropRadius,
        densitySwapMinimumSpeed = DENSITY_SWAP_MINIMUM_SPEED,
        densitySwapMaximumSpeed = DENSITY_SWAP_MAXIMUM_SPEED,
        types = {},
        selectedLiquidIndices = {},
    }, Simulation)
    for kind = 1, 3 do
        local catalogIndex = selectedLiquidIndices and selectedLiquidIndices[kind]
            or Simulation.defaultLiquidIndices[kind]
        catalogIndex = math.floor(clamp(catalogIndex, 1, #Simulation.liquidCatalog))
        self.types[kind] = Simulation.liquidCatalog[catalogIndex]
        self.selectedLiquidIndices[kind] = catalogIndex
    end
    self:reset(bounds)
    return self
end

function Simulation:setDensitySwapSpeeds(minimumSpeed, maximumSpeed)
    self.densitySwapMinimumSpeed = clamp(
        minimumSpeed,
        DENSITY_SWAP_MINIMUM_SPEED,
        DENSITY_SWAP_MAXIMUM_SPEED
    )
    self.densitySwapMaximumSpeed = clamp(
        maximumSpeed,
        self.densitySwapMinimumSpeed,
        DENSITY_SWAP_MAXIMUM_SPEED
    )
end

function Simulation:setDropRadius(radius)
    self.dropRadius = clamp(radius, 4, 42)
    for _, drop in ipairs(self.drops) do
        drop.radius = self.dropRadius
        drop.x = clamp(drop.x, self.bounds.left + drop.radius, self.bounds.right - drop.radius)
        drop.y = clamp(drop.y, self.bounds.top + drop.radius, self.bounds.bottom - drop.radius)
    end
end

function Simulation:setTypeLiquid(kind, catalogIndex)
    if type(kind) ~= "number"
        or type(catalogIndex) ~= "number"
        or kind < 1
        or kind > #self.types
        or kind % 1 ~= 0
    then
        return false
    end

    catalogIndex = math.floor(catalogIndex)
    local liquid = Simulation.liquidCatalog[catalogIndex]
    if not liquid then
        return false
    end

    self.types[kind] = liquid
    self.selectedLiquidIndices[kind] = catalogIndex
    for _, drop in ipairs(self.drops) do
        if drop.kind == kind then
            drop.density = liquid.density
            drop.opacity = liquid.opacity
            drop.color = liquid.color
        end
    end
    return true
end

function Simulation:setBounds(bounds)
    self.bounds = bounds
    for _, drop in ipairs(self.drops) do
        drop.x = clamp(drop.x, bounds.left + drop.radius, bounds.right - drop.radius)
        drop.y = clamp(drop.y, bounds.top + drop.radius, bounds.bottom - drop.radius)
    end
end

function Simulation:reset(bounds)
    self:setBounds(bounds)
    self.drops = {}
    self.accumulator = 0
    self.densitySwapScanCursor = 1

    local kinds = {}
    local countPerType = math.floor(DROP_COUNT / #self.types)
    local remainder = DROP_COUNT % #self.types
    for kind in ipairs(self.types) do
        local count = countPerType + (kind <= remainder and 1 or 0)
        for _ = 1, count do
            kinds[#kinds + 1] = kind
        end
    end
    for index = #kinds, 2, -1 do
        local swapIndex = love.math.random(index)
        kinds[index], kinds[swapIndex] = kinds[swapIndex], kinds[index]
    end

    local radius = self.dropRadius
    local availableWidth = math.max(0, bounds.right - bounds.left - radius * 2)
    local availableHeight = math.max(0, bounds.bottom - bounds.top - radius * 2)
    local spacingX = radius * 2
    local spacingY = radius * math.sqrt(3)
    local columns = math.max(1, math.min(34, math.floor(availableWidth / spacingX) + 1))
    local rowCount = math.ceil(#kinds / columns)
    local gridWidth = (columns - 1) * spacingX + spacingX * 0.5
    local startX = bounds.left + radius + (availableWidth - gridWidth) * 0.5
    local startY = bounds.top + radius
    if rowCount > 1 then
        spacingY = math.min(spacingY, availableHeight / (rowCount - 1))
    end

    for index, kind in ipairs(kinds) do
        local column = (index - 1) % columns
        local row = math.floor((index - 1) / columns)
        self:addDrop(
            kind,
            startX + column * spacingX + row % 2 * spacingX * 0.5 + love.math.random() * 0.4 - 0.2,
            startY + row * spacingY + love.math.random() * 0.4 - 0.2
        )
    end
end

function Simulation:addDrop(kind, x, y)
    local liquid = self.types[kind]
    if not liquid then
        return false
    end

    local bounds = self.bounds
    self.drops[#self.drops + 1] = {
        kind = kind,
        density = liquid.density,
        opacity = liquid.opacity,
        color = liquid.color,
        radius = self.dropRadius,
        x = clamp(x, bounds.left + self.dropRadius, bounds.right - self.dropRadius),
        y = clamp(y, bounds.top + self.dropRadius, bounds.bottom - self.dropRadius),
        vx = love.math.random() * 24 - 12,
        vy = 0,
    }
    return true
end

function Simulation:update(dt)
    self.accumulator = self.accumulator + math.min(dt, 0.05)

    while self.accumulator >= FIXED_STEP do
        local step = FIXED_STEP
        self.accumulator = self.accumulator - step

        for _, drop in ipairs(self.drops) do
            drop.vy = drop.vy + GRAVITY * step
            drop.vx = drop.vx * 0.998
            drop.vy = drop.vy * 0.998
            drop.x = drop.x + drop.vx * step
            drop.y = drop.y + drop.vy * step
        end
    end
end

function Simulation:getVisualPosition(drop)
    return drop.x, drop.y
end

function Simulation:countByType()
    local counts = {}
    for kind in ipairs(self.types) do
        counts[kind] = 0
    end
    for _, drop in ipairs(self.drops) do
        counts[drop.kind] = counts[drop.kind] + 1
    end
    return counts
end

return Simulation
