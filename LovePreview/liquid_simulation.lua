local Simulation = {}
Simulation.__index = Simulation

Simulation.liquidCatalog = require("liquid_catalog")

local GRAVITY = 430
local SORT_STRENGTH = 1900
local FIXED_STEP = 1 / 60
local RESTITUTION = 0.08

Simulation.defaultDropRadius = 30
Simulation.maxLiquidTypes = 3
Simulation.defaultDropCount = 1980
Simulation.maxDropCount = 10000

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

function Simulation.new(bounds, selectedLiquidIndices, dropCount)
    selectedLiquidIndices = selectedLiquidIndices or Simulation.defaultLiquidIndices
    if #selectedLiquidIndices > Simulation.maxLiquidTypes then
        error("At most 3 liquid types are supported")
    end
    local self = setmetatable({
        bounds = bounds,
        drops = {},
        accumulator = 0,
        dropRadius = Simulation.defaultDropRadius,
        dropCount = math.floor(clamp(
            dropCount or Simulation.defaultDropCount,
            0,
            Simulation.maxDropCount
        )),
        types = {},
        selectedLiquidIndices = {},
    }, Simulation)
    for kind, selectedIndex in ipairs(selectedLiquidIndices) do
        local catalogIndex = selectedIndex
        catalogIndex = math.floor(clamp(catalogIndex, 1, #Simulation.liquidCatalog))
        self.types[kind] = Simulation.liquidCatalog[catalogIndex]
        self.selectedLiquidIndices[kind] = catalogIndex
    end
    if #self.types == 0 then
        error("At least one liquid type is required")
    end
    self:reset(bounds)
    return self
end

function Simulation:setDropRadius(radius)
    self.dropRadius = clamp(radius, 4, 42)
    for _, drop in ipairs(self.drops) do
        drop.radius = self.dropRadius
        drop.x = clamp(drop.x, self.bounds.left + drop.radius, self.bounds.right - drop.radius)
        drop.y = clamp(drop.y, self.bounds.top + drop.radius, self.bounds.bottom - drop.radius)
    end
end

function Simulation:setDropCount(count)
    if type(count) ~= "number" then
        return false
    end

    count = math.floor(clamp(count, 0, Simulation.maxDropCount) + 0.5)
    local currentCount = #self.drops
    if count < currentCount then
        for index = currentCount, count + 1, -1 do
            self.drops[index] = nil
        end
    elseif count > currentCount then
        local bounds = self.bounds
        local width = math.max(0, bounds.right - bounds.left - self.dropRadius * 2)
        local height = math.max(0, bounds.bottom - bounds.top - self.dropRadius * 2)
        for index = currentCount + 1, count do
            local kind = (index - 1) % #self.types + 1
            self:addDrop(
                kind,
                bounds.left + self.dropRadius + love.math.random() * width,
                bounds.top + self.dropRadius + love.math.random() * height
            )
        end
    end

    self.dropCount = #self.drops
    return true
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

function Simulation:addTypeLiquid(catalogIndex)
    if #self.types >= Simulation.maxLiquidTypes then
        return false
    end

    catalogIndex = catalogIndex or (#self.types % #Simulation.liquidCatalog) + 1
    if type(catalogIndex) ~= "number" or catalogIndex % 1 ~= 0 then
        return false
    end

    local liquid = Simulation.liquidCatalog[catalogIndex]
    if not liquid then
        return false
    end

    self.types[#self.types + 1] = liquid
    self.selectedLiquidIndices[#self.selectedLiquidIndices + 1] = catalogIndex
    return #self.types
end

function Simulation:removeTypeLiquid(kind)
    if type(kind) ~= "number"
        or kind % 1 ~= 0
        or kind < 1
        or kind > #self.types
        or #self.types <= 1
    then
        return false
    end

    table.remove(self.types, kind)
    table.remove(self.selectedLiquidIndices, kind)
    local remainingDrops = {}
    for _, drop in ipairs(self.drops) do
        if drop.kind ~= kind then
            if drop.kind > kind then
                drop.kind = drop.kind - 1
            end
            remainingDrops[#remainingDrops + 1] = drop
        end
    end
    self.drops = remainingDrops
    self.dropCount = #self.drops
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

    local kinds = {}
    local countPerType = math.floor(self.dropCount / #self.types)
    local remainder = self.dropCount % #self.types
    for kind in ipairs(self.types) do
        local count = countPerType + (kind <= remainder and 1 or 0)
        for _ = 1, count do
            kinds[#kinds + 1] = kind
        end
    end
    for index = #kinds, 2, -1 do
        local randomIndex = love.math.random(index)
        kinds[index], kinds[randomIndex] = kinds[randomIndex], kinds[index]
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
    self.dropCount = #self.drops
    return true
end

local function applyDensitySorting(drops, dt)
    for first = 1, #drops - 1 do
        local a = drops[first]
        for second = first + 1, #drops do
            local b = drops[second]
            local dx = b.x - a.x
            local dy = b.y - a.y
            local distanceSquared = dx * dx + dy * dy
            local range = a.radius + b.radius + 6

            if distanceSquared > 0 and distanceSquared < range * range then
                local upper, lower
                if a.y < b.y then
                    upper, lower = a, b
                else
                    upper, lower = b, a
                end

                local densityDifference = upper.density - lower.density
                if densityDifference > 0 then
                    local distance = math.sqrt(distanceSquared)
                    local proximity = 0.65 + 0.35 * (1 - distance / range)
                    local acceleration = densityDifference * SORT_STRENGTH * proximity
                    upper.vy = upper.vy + acceleration * dt
                    lower.vy = lower.vy - acceleration * dt
                end
            end
        end
    end
end

local function resolveCollisions(drops)
    for first = 1, #drops - 1 do
        local a = drops[first]
        for second = first + 1, #drops do
            local b = drops[second]
            local dx = b.x - a.x
            local dy = b.y - a.y
            local minimumDistance = a.radius + b.radius
            local distanceSquared = dx * dx + dy * dy

            if distanceSquared < minimumDistance * minimumDistance then
                local distance
                local nx, ny
                if distanceSquared < 0.0001 then
                    distance = 0
                    nx, ny = 1, 0
                else
                    distance = math.sqrt(distanceSquared)
                    nx, ny = dx / distance, dy / distance
                end

                local inverseMassA = 1 / a.density
                local inverseMassB = 1 / b.density
                local inverseMassSum = inverseMassA + inverseMassB
                local overlap = minimumDistance - distance
                local correction = overlap * 0.82 / inverseMassSum
                a.x = a.x - nx * correction * inverseMassA
                a.y = a.y - ny * correction * inverseMassA
                b.x = b.x + nx * correction * inverseMassB
                b.y = b.y + ny * correction * inverseMassB

                local relativeVelocityX = b.vx - a.vx
                local relativeVelocityY = b.vy - a.vy
                local approachSpeed = relativeVelocityX * nx + relativeVelocityY * ny
                if approachSpeed < 0 then
                    local impulse = -(1 + RESTITUTION) * approachSpeed / inverseMassSum
                    a.vx = a.vx - impulse * inverseMassA * nx
                    a.vy = a.vy - impulse * inverseMassA * ny
                    b.vx = b.vx + impulse * inverseMassB * nx
                    b.vy = b.vy + impulse * inverseMassB * ny
                end
            end
        end
    end
end

local function containDrop(drop, bounds)
    local left = bounds.left + drop.radius
    local right = bounds.right - drop.radius
    local top = bounds.top + drop.radius
    local bottom = bounds.bottom - drop.radius

    if drop.x < left then
        drop.x = left
        drop.vx = math.abs(drop.vx) * RESTITUTION
    elseif drop.x > right then
        drop.x = right
        drop.vx = -math.abs(drop.vx) * RESTITUTION
    end

    if drop.y < top then
        drop.y = top
        drop.vy = math.abs(drop.vy) * RESTITUTION
    elseif drop.y > bottom then
        drop.y = bottom
        drop.vy = -math.abs(drop.vy) * RESTITUTION
    end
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
            containDrop(drop, self.bounds)
        end

        applyDensitySorting(self.drops, step)
        resolveCollisions(self.drops)
        resolveCollisions(self.drops)

        for _, drop in ipairs(self.drops) do
            containDrop(drop, self.bounds)
        end

    end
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
