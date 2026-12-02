local Simulation = {}
Simulation.__index = Simulation

Simulation.liquidCatalog = require("liquid_catalog")

local DROP_COUNT = 198
local GRAVITY = 430
local SORT_STRENGTH = 1900
local FIXED_STEP = 1 / 60
local RESTITUTION = 0.08
local DENSITY_SWAP_MINIMUM_SPEED = 60
local DENSITY_SWAP_MAXIMUM_SPEED = 300
local DENSITY_SWAP_FULL_SPEED_DIFFERENCE = 0.5
local DENSITY_SWAP_COMPARISON_TOLERANCE = 0.005
local DENSITY_SWAP_CANDIDATE_BUDGET = 96
local DENSITY_SWAP_REFERENCE_RADIUS = 30
local DENSITY_SWAP_NEIGHBOR_MOVEMENT_THRESHOLD = 0.5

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

local function isDensitySwapActive(drop)
    return drop.densitySwapProgress and drop.densitySwapProgress >= 0
end

local function clearDensitySwap(drop)
    drop.densitySwapProgress = -1
    drop.densitySwapSpeed = nil
    drop.densitySwapFromX = nil
    drop.densitySwapFromY = nil
    drop.densitySwapToX = nil
    drop.densitySwapToY = nil
    drop.densitySwapPartner = nil
end

local function abortDensitySwap(drop)
    local partner = drop.densitySwapPartner
    clearDensitySwap(drop)
    if partner then
        clearDensitySwap(partner)
    end
end

local function getVisualPosition(drop)
    local progress = drop.densitySwapProgress
    if not progress or progress < 0 then
        return drop.x, drop.y
    end

    return drop.densitySwapFromX
            + (drop.densitySwapToX - drop.densitySwapFromX) * progress,
        drop.densitySwapFromY
            + (drop.densitySwapToY - drop.densitySwapFromY) * progress
end

local function updateDensitySwapProgress(drops, dt, fallbackSpeed)
    for _, drop in ipairs(drops) do
        if isDensitySwapActive(drop) then
            local distanceX = drop.densitySwapToX - drop.densitySwapFromX
            local distanceY = drop.densitySwapToY - drop.densitySwapFromY
            local distance = math.sqrt(
                distanceX * distanceX + distanceY * distanceY
            )
            local speed = drop.densitySwapSpeed or fallbackSpeed
            drop.densitySwapProgress = math.min(
                1,
                drop.densitySwapProgress
                    + dt * speed / math.max(distance, 0.0001)
            )
            if drop.densitySwapProgress >= 1 then
                drop.x = drop.densitySwapToX
                drop.y = drop.densitySwapToY
                clearDensitySwap(drop)
            end
        end
    end
end

local function isNear(x, y, otherX, otherY, rangeSquared)
    local dx = otherX - x
    local dy = otherY - y
    return dx * dx + dy * dy <= rangeSquared
end

local function isNearSwapPath(participant, neighbor)
    local range = participant.radius + neighbor.radius + 6
    local rangeSquared = range * range
    local participantX, participantY = getVisualPosition(participant)

    return isNear(
            participant._previousVisualX,
            participant._previousVisualY,
            neighbor._previousX,
            neighbor._previousY,
            rangeSquared
        )
        or isNear(
            participant._previousVisualX,
            participant._previousVisualY,
            neighbor.x,
            neighbor.y,
            rangeSquared
        )
        or isNear(
            participantX,
            participantY,
            neighbor._previousX,
            neighbor._previousY,
            rangeSquared
        )
        or isNear(
            participantX,
            participantY,
            neighbor.x,
            neighbor.y,
            rangeSquared
        )
end

local function abortSwapsNearMovingDrops(drops)
    local movementThresholdSquared =
        DENSITY_SWAP_NEIGHBOR_MOVEMENT_THRESHOLD
        * DENSITY_SWAP_NEIGHBOR_MOVEMENT_THRESHOLD

    for _, drop in ipairs(drops) do
        if isDensitySwapActive(drop) then
            local partner = drop.densitySwapPartner
            local shouldAbort = false

            for _, neighbor in ipairs(drops) do
                if neighbor ~= drop and neighbor ~= partner then
                    local dx = neighbor.x - neighbor._previousX
                    local dy = neighbor.y - neighbor._previousY
                    if dx * dx + dy * dy > movementThresholdSquared
                        and (
                            isNearSwapPath(drop, neighbor)
                            or (partner and isNearSwapPath(partner, neighbor))
                        )
                    then
                        shouldAbort = true
                        break
                    end
                end
            end

            if shouldAbort then
                abortDensitySwap(drop)
            end
        end
    end
end

local function isContained(drop, bounds)
    return drop.x >= bounds.left + drop.radius
        and drop.x <= bounds.right - drop.radius
        and drop.y >= bounds.top + drop.radius
        and drop.y <= bounds.bottom - drop.radius
end

local function findHigherDensityDrop(drops, dropIndex)
    local drop = drops[dropIndex]
    local radius = drop.radius
    local maximumOffsetSquared = radius * radius * 0.85 * 0.85
    local targetOffsets = {
        { x = 0, y = -radius * 2 },
        { x = -radius, y = -radius * math.sqrt(3) },
        { x = radius, y = -radius * math.sqrt(3) },
    }
    local highestDensity = drop.density + DENSITY_SWAP_COMPARISON_TOLERANCE
    local higherDensityIndex

    for neighborIndex, neighbor in ipairs(drops) do
        if neighborIndex ~= dropIndex
            and not isDensitySwapActive(neighbor)
            and neighbor.density > highestDensity
        then
            local dx = neighbor.x - drop.x
            local dy = neighbor.y - drop.y
            for _, offset in ipairs(targetOffsets) do
                local offsetX = dx - offset.x
                local offsetY = dy - offset.y
                if offsetX * offsetX + offsetY * offsetY <= maximumOffsetSquared then
                    highestDensity = neighbor.density
                    higherDensityIndex = neighborIndex
                    break
                end
            end
        end
    end

    return higherDensityIndex
end

local function tryStartDensitySwaps(self)
    local drops = self.drops
    local count = #drops
    if count == 0 then
        return false
    end

    local candidatesToCheck = math.min(count, DENSITY_SWAP_CANDIDATE_BUDGET)
    local startIndex = math.floor(love.math.random() * count) + 1

    for candidateOffset = 0, candidatesToCheck - 1 do
        local dropIndex = (startIndex + candidateOffset - 1) % count + 1
        local drop = drops[dropIndex]

        if not isDensitySwapActive(drop)
            and isContained(drop, self.bounds)
        then
            local higherDensityIndex = findHigherDensityDrop(drops, dropIndex)
            if higherDensityIndex then
                local higherDensityDrop = drops[higherDensityIndex]
                local densityRatio = clamp(
                    (higherDensityDrop.density - drop.density)
                        / DENSITY_SWAP_FULL_SPEED_DIFFERENCE,
                    0,
                    1
                )
                local baseSpeed = self.densitySwapMinimumSpeed
                    + (self.densitySwapMaximumSpeed - self.densitySwapMinimumSpeed)
                        * densityRatio
                local sizeScale = drop.radius / DENSITY_SWAP_REFERENCE_RADIUS
                local swapSpeed = baseSpeed * sizeScale
                drop.densitySwapProgress = 0
                drop.densitySwapSpeed = swapSpeed
                higherDensityDrop.densitySwapProgress = 0
                higherDensityDrop.densitySwapSpeed = swapSpeed
                drop.densitySwapPartner = higherDensityDrop
                higherDensityDrop.densitySwapPartner = drop
                drop.densitySwapFromX = drop.x
                drop.densitySwapFromY = drop.y
                drop.densitySwapToX = higherDensityDrop.x
                drop.densitySwapToY = higherDensityDrop.y
                higherDensityDrop.densitySwapFromX = higherDensityDrop.x
                higherDensityDrop.densitySwapFromY = higherDensityDrop.y
                higherDensityDrop.densitySwapToX = drop.x
                higherDensityDrop.densitySwapToY = drop.y

                drop.x, higherDensityDrop.x = higherDensityDrop.x, drop.x
                drop.y, higherDensityDrop.y = higherDensityDrop.y, drop.y
                drop.vx, drop.vy = 0, 0
                higherDensityDrop.vx, higherDensityDrop.vy = 0, 0
                return true
            end
        end
    end

    return false
end

function Simulation:update(dt)
    self.accumulator = self.accumulator + math.min(dt, 0.05)
    local startedSwapThisUpdate = false

    while self.accumulator >= FIXED_STEP do
        local step = FIXED_STEP
        self.accumulator = self.accumulator - step
        for _, drop in ipairs(self.drops) do
            local visualX, visualY = getVisualPosition(drop)
            drop._previousX = drop.x
            drop._previousY = drop.y
            drop._previousVisualX = visualX
            drop._previousVisualY = visualY
        end
        updateDensitySwapProgress(self.drops, step, self.densitySwapMinimumSpeed)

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

        abortSwapsNearMovingDrops(self.drops)

        if not startedSwapThisUpdate then
            startedSwapThisUpdate = tryStartDensitySwaps(self)
        end
    end
end

function Simulation:getVisualPosition(drop)
    return getVisualPosition(drop)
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
