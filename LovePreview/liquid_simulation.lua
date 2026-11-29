local Simulation = {}
Simulation.__index = Simulation

Simulation.liquidCatalog = require("liquid_catalog")

local DROP_COUNT = 198
local GRAVITY = 430
local FIXED_STEP = 1 / 60
local RESTITUTION = 0.08
local DENSITY_SWAP_MINIMUM_SPEED = 60
local DENSITY_SWAP_MAXIMUM_SPEED = 300
local DENSITY_SWAP_FULL_SPEED_DIFFERENCE = 0.5
local DENSITY_SWAP_COMPARISON_TOLERANCE = 0.005
local DENSITY_SWAP_CANDIDATE_BUDGET = 96
local DENSITY_SWAP_MAXIMUM_QUALIFICATION_SPEED_PER_RADIUS = 1
local DENSITY_SWAP_SUPPORT_RADIUS_MULTIPLIER = 3
local DENSITY_SWAP_MINIMUM_SUPPORT_COUNT = 8

Simulation.defaultDropRadius = 30
Simulation.minimumDensitySwapSpeed = DENSITY_SWAP_MINIMUM_SPEED
Simulation.maximumDensitySwapSpeed = DENSITY_SWAP_MAXIMUM_SPEED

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

local function getDensitySwapVisualPosition(drop)
    local progress = drop.densitySwapProgress
    if not progress or progress < 0 then
        return drop.x, drop.y
    end

    return drop.densitySwapFromX
            + (drop.x - drop.densitySwapFromX) * progress,
        drop.densitySwapFromY
            + (drop.y - drop.densitySwapFromY) * progress
end

local function clearDensitySwap(drop)
    drop.densitySwapProgress = -1
    drop.densitySwapSpeed = nil
    drop.densitySwapFromX = nil
    drop.densitySwapFromY = nil
    drop.densitySwapToX = nil
    drop.densitySwapToY = nil
    drop.densitySwapPartner = nil
    drop.densitySwapPartnerIndex = nil
end

local function cancelDensitySwap(drop)
    local partner = drop.densitySwapPartner
    drop.x = drop.densitySwapFromX
    drop.y = drop.densitySwapFromY
    drop.vx, drop.vy = 0, 0
    if partner then
        partner.x = partner.densitySwapFromX
        partner.y = partner.densitySwapFromY
        partner.vx, partner.vy = 0, 0
        clearDensitySwap(partner)
    end
    clearDensitySwap(drop)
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
                local partner = drop.densitySwapPartner
                if partner then
                    partner.x = partner.densitySwapToX
                    partner.y = partner.densitySwapToY
                    clearDensitySwap(partner)
                end
                clearDensitySwap(drop)
            end
        end
    end
end

local function isContainedPosition(x, y, radius, bounds)
    return x >= bounds.left + radius
        and x <= bounds.right - radius
        and y >= bounds.top + radius
        and y <= bounds.bottom - radius
end

local function isContained(drop, bounds)
    return isContainedPosition(drop.x, drop.y, drop.radius, bounds)
end

local function getDensitySwapSector(x, y)
    local absoluteX = math.abs(x)
    local absoluteY = math.abs(y)
    if absoluteY > absoluteX * 2 then
        return y > 0 and 1 or 5
    end
    if absoluteX > absoluteY * 2 then
        return x > 0 and 3 or 7
    end
    if x > 0 then
        return y > 0 and 2 or 4
    end
    return y > 0 and 8 or 6
end

local function buildDensitySwapGrid(drops, cellSize)
    local grid = {
        cellSize = cellSize,
        cells = {},
    }

    for _, drop in ipairs(drops) do
        local x, y = getDensitySwapVisualPosition(drop)
        local cellX = math.floor(x / cellSize)
        local cellY = math.floor(y / cellSize)
        local column = grid.cells[cellX]
        if not column then
            column = {}
            grid.cells[cellX] = column
        end
        local cell = column[cellY]
        if not cell then
            cell = {}
            column[cellY] = cell
        end
        cell[#cell + 1] = drop
    end

    return grid
end

local function hasDenseNeighbors(grid, drop, excludedDrop, bounds)
    local centerX, centerY = getDensitySwapVisualPosition(drop)
    local supportRadius = drop.radius * DENSITY_SWAP_SUPPORT_RADIUS_MULTIPLIER
    local supportRadiusSquared = supportRadius * supportRadius
    local cellX = math.floor(centerX / grid.cellSize)
    local cellY = math.floor(centerY / grid.cellSize)
    local searchCells = math.ceil(supportRadius / grid.cellSize) + 1
    local sectors = {}
    local sectorCount = 0
    local neighborCount = 0

    for offsetX = -searchCells, searchCells do
        local column = grid.cells[cellX + offsetX]
        if column then
            for offsetY = -searchCells, searchCells do
                local cell = column[cellY + offsetY]
                if cell then
                    for _, neighbor in ipairs(cell) do
                        if neighbor ~= drop
                            and neighbor ~= excludedDrop
                        then
                            local neighborX, neighborY =
                                getDensitySwapVisualPosition(neighbor)
                            local dx = neighborX - centerX
                            local dy = neighborY - centerY
                            local distanceSquared = dx * dx + dy * dy
                            if distanceSquared > 0.0001
                                and distanceSquared <= supportRadiusSquared
                                and isContainedPosition(
                                    neighborX,
                                    neighborY,
                                    neighbor.radius,
                                    bounds
                                )
                            then
                                neighborCount = neighborCount + 1
                                local sector = getDensitySwapSector(dx, dy)
                                if not sectors[sector] then
                                    sectors[sector] = true
                                    sectorCount = sectorCount + 1
                                end
                                if neighborCount >= DENSITY_SWAP_MINIMUM_SUPPORT_COUNT
                                    and sectorCount == 8
                                then
                                    return true
                                end
                            end
                        end
                    end
                end
            end
        end
    end

    return false
end

local function hasDensitySwapSupport(grid, drop, partner, bounds)
    return hasDenseNeighbors(grid, drop, partner, bounds)
        and hasDenseNeighbors(grid, partner, drop, bounds)
end

local function cancelUnsupportedDensitySwaps(drops, grid, bounds)
    for index, drop in ipairs(drops) do
        local partner = drop.densitySwapPartner
        local partnerIndex = drop.densitySwapPartnerIndex
        if isDensitySwapActive(drop)
            and partner
            and partnerIndex
            and index < partnerIndex
            and not hasDensitySwapSupport(grid, drop, partner, bounds)
        then
            cancelDensitySwap(drop)
        end
    end
end

local function findHigherDensityDrop(drops, dropIndex, bounds)
    local drop = drops[dropIndex]
    local radius = drop.radius
    local maximumQualificationSpeed =
        radius * DENSITY_SWAP_MAXIMUM_QUALIFICATION_SPEED_PER_RADIUS
    local maximumQualificationSpeedSquared =
        maximumQualificationSpeed * maximumQualificationSpeed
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
            and neighbor.radius == drop.radius
            and isContained(neighbor, bounds)
            and neighbor.vx * neighbor.vx + neighbor.vy * neighbor.vy
                <= maximumQualificationSpeedSquared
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

local function tryStartDensitySwaps(self, grid)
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
        local maximumQualificationSpeed =
            drop.radius * DENSITY_SWAP_MAXIMUM_QUALIFICATION_SPEED_PER_RADIUS

        if not isDensitySwapActive(drop)
            and isContained(drop, self.bounds)
            and drop.vx * drop.vx + drop.vy * drop.vy
                <= maximumQualificationSpeed * maximumQualificationSpeed
        then
            local higherDensityIndex = findHigherDensityDrop(
                drops,
                dropIndex,
                self.bounds
            )
            if higherDensityIndex then
                local higherDensityDrop = drops[higherDensityIndex]
                if hasDensitySwapSupport(
                    grid,
                    drop,
                    higherDensityDrop,
                    self.bounds
                ) then
                    local densitySpeedFactor = clamp(
                        (higherDensityDrop.density - drop.density)
                            / DENSITY_SWAP_FULL_SPEED_DIFFERENCE,
                        0,
                        1
                    )
                    local swapSpeed = self.densitySwapMinimumSpeed
                        + (self.densitySwapMaximumSpeed - self.densitySwapMinimumSpeed)
                            * densitySpeedFactor
                    drop.densitySwapProgress = 0
                    drop.densitySwapSpeed = swapSpeed
                    higherDensityDrop.densitySwapProgress = 0
                    higherDensityDrop.densitySwapSpeed = swapSpeed
                    drop.densitySwapFromX = drop.x
                    drop.densitySwapFromY = drop.y
                    drop.densitySwapToX = higherDensityDrop.x
                    drop.densitySwapToY = higherDensityDrop.y
                    higherDensityDrop.densitySwapFromX = higherDensityDrop.x
                    higherDensityDrop.densitySwapFromY = higherDensityDrop.y
                    higherDensityDrop.densitySwapToX = drop.x
                    higherDensityDrop.densitySwapToY = drop.y
                    drop.densitySwapPartner = higherDensityDrop
                    drop.densitySwapPartnerIndex = higherDensityIndex
                    higherDensityDrop.densitySwapPartner = drop
                    higherDensityDrop.densitySwapPartnerIndex = dropIndex

                    drop.x, higherDensityDrop.x = higherDensityDrop.x, drop.x
                    drop.y, higherDensityDrop.y = higherDensityDrop.y, drop.y
                    drop.vx, drop.vy = 0, 0
                    higherDensityDrop.vx, higherDensityDrop.vy = 0, 0
                    return true
                end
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
        updateDensitySwapProgress(self.drops, step, self.densitySwapMinimumSpeed)

        for _, drop in ipairs(self.drops) do
            drop.vy = drop.vy + GRAVITY * step
            drop.vx = drop.vx * 0.998
            drop.vy = drop.vy * 0.998
            drop.x = drop.x + drop.vx * step
            drop.y = drop.y + drop.vy * step
            containDrop(drop, self.bounds)
        end

        resolveCollisions(self.drops)
        resolveCollisions(self.drops)

        for _, drop in ipairs(self.drops) do
            containDrop(drop, self.bounds)
        end

        local swapGrid = buildDensitySwapGrid(
            self.drops,
            self.dropRadius * 2 + 6
        )
        cancelUnsupportedDensitySwaps(self.drops, swapGrid, self.bounds)

        if not startedSwapThisUpdate then
            startedSwapThisUpdate = tryStartDensitySwaps(self, swapGrid)
        end
    end
end

function Simulation:getVisualPosition(drop)
    return getDensitySwapVisualPosition(drop)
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
