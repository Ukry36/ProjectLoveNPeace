import { createHash } from 'node:crypto';
import { appendFileSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { gzipSync } from 'node:zlib';

const [weatherPath, coordinatePath, shorelinePath, outputPath] = process.argv.slice(2);
if (!outputPath) {
  throw new Error('Usage: node build_buoy_weather_grid.mjs WEATHER.csv STATIONS.csv GSHHS_f_L1.shp OUTPUT');
}

const west = 122.75, south = 31.25;
const width = 96, height = 81;
const step = 0.10, routeStep = 0.025, routeRatio = step / routeStep;
const maskWidth = (width - 1) * routeRatio + 1;
const maskHeight = (height - 1) * routeRatio + 1;
// Allow routes around land that extends beyond the output bounds, including Kyushu.
const westPadding = 40, southPadding = 70;
const routeWest = west - westPadding * routeStep, routeSouth = south - southPadding * routeStep;
const routeWidth = maskWidth + westPadding + 40;
const routeHeight = maskHeight + southPadding + 20;
const routeSize = routeWidth * routeHeight;
const radians = Math.PI / 180;
const kmPerDegree = 6371 * radians;
const qualityControl = { wavePeriodLimitSeconds: 30, rejectedWavePeriods: 0,
  incompleteWaveHeightTriples: 0, unorderedWaveHeightTriples: 0, isolatedPressureSpikes: 0 };
const fields = [
  ['windEastward', 'm/s', 0.01, 'air'],
  ['windNorthward', 'm/s', 0.01, 'air'],
  ['gustSpeed', 'm/s', 0.01, 'air'],
  ['localPressure', 'hPa', 0.1, 'air'],
  ['humidity', '%', 0.1, 'air'],
  ['airTemperature', '°C', 0.01, 'air'],
  ['waterTemperature', '°C', 0.01, 'water'],
  ['maximumWaveHeight', 'm', 0.01, 'water'],
  ['significantWaveHeight', 'm', 0.01, 'water'],
  ['averageWaveHeight', 'm', 0.01, 'water'],
  ['wavePeriod', 's', 0.01, 'water'],
  ['waveDirectionSin', '1', 0.0001, 'water'],
  ['waveDirectionCos', '1', 0.0001, 'water'],
];

function csvLines(csv) {
  return csv.toString('utf8').replace(/^\uFEFF/, '').trim().split(/\r?\n/).slice(1);
}

function distanceKm(lon1, lat1, lon2, lat2) {
  const halfLat = Math.sin((lat2 - lat1) * radians / 2);
  const halfLon = Math.sin((lon2 - lon1) * radians / 2);
  const a = halfLat ** 2 + Math.cos(lat1 * radians) * Math.cos(lat2 * radians) * halfLon ** 2;
  return 12742 * Math.asin(Math.sqrt(a));
}

function rasterizeLand(file) {
  if (file.readInt32BE(0) !== 9994 || file.readInt32LE(32) !== 5 || file.readInt32BE(24) * 2 !== file.length) {
    throw new Error('Expected a complete GSHHG level-1 polygon shapefile.');
  }
  const crossings = Array.from({ length: routeHeight }, () => []);
  const east = routeWest + (routeWidth - 1) * routeStep;
  const north = routeSouth + (routeHeight - 1) * routeStep;
  for (let offset = 100; offset < file.length;) {
    const record = offset + 8;
    offset = record + file.readInt32BE(offset + 4) * 2;
    if (file.readInt32LE(record) !== 5 || file.readDoubleLE(record + 4) > east ||
        file.readDoubleLE(record + 20) < routeWest || file.readDoubleLE(record + 12) > north ||
        file.readDoubleLE(record + 28) < routeSouth) continue;

    const partCount = file.readInt32LE(record + 36);
    const pointCount = file.readInt32LE(record + 40);
    const points = record + 44 + partCount * 4;
    for (let part = 0; part < partCount; part++) {
      const start = file.readInt32LE(record + 44 + part * 4);
      const end = part + 1 === partCount ? pointCount : file.readInt32LE(record + 48 + part * 4);
      let previous = points + (end - 1) * 16;
      for (let index = start; index < end; index++) {
        const current = points + index * 16;
        const y1 = file.readDoubleLE(previous + 8), y2 = file.readDoubleLE(current + 8);
        const x1 = file.readDoubleLE(previous), x2 = file.readDoubleLE(current);
        previous = current;
        if (y1 === y2) continue;
        const firstRow = Math.max(0, Math.ceil((Math.min(y1, y2) - routeSouth) / routeStep));
        const endRow = Math.min(routeHeight, Math.ceil((Math.max(y1, y2) - routeSouth) / routeStep));
        for (let row = firstRow; row < endRow; row++) {
          const latitude = routeSouth + row * routeStep;
          crossings[row].push(x1 + (x2 - x1) * (latitude - y1) / (y2 - y1));
        }
      }
    }
  }

  const land = new Uint8Array(routeSize);
  for (let row = 0; row < routeHeight; row++) {
    const xs = crossings[row].sort((a, b) => a - b);
    if (xs.length % 2 !== 0) throw new Error(`Unpaired coastline crossing on row ${row}.`);
    for (let i = 0; i < xs.length; i += 2) {
      const firstColumn = Math.max(0, Math.ceil((xs[i] - routeWest) / routeStep));
      const endColumn = Math.min(routeWidth, Math.ceil((xs[i + 1] - routeWest) / routeStep));
      if (firstColumn < endColumn) {
        land.fill(1, row * routeWidth + firstColumn, row * routeWidth + endColumn);
      }
    }
  }
  return land;
}

function makeWaterGraph(land) {
  const eastWestKm = Array.from({ length: routeHeight }, (_, row) =>
    kmPerDegree * routeStep * Math.cos((routeSouth + row * routeStep) * radians));
  const northSouthKm = kmPerDegree * routeStep;
  const neighbors = new Int32Array(routeSize * 8).fill(-1);
  const lengths = new Float32Array(neighbors.length);
  for (let y = 0; y < routeHeight; y++) {
    for (let x = 0; x < routeWidth; x++) {
      const cell = y * routeWidth + x;
      if (land[cell]) continue;
      let edge = cell * 8;
      for (let dy = -1; dy <= 1; dy++) {
        for (let dx = -1; dx <= 1; dx++) {
          if ((!dx && !dy) || x + dx < 0 || x + dx >= routeWidth || y + dy < 0 || y + dy >= routeHeight) continue;
          const next = cell + dy * routeWidth + dx;
          if (land[next] || (dx && dy && (land[cell + dx] || land[cell + dy * routeWidth]))) continue;
          const horizontal = dx * (eastWestKm[y] + eastWestKm[y + dy]) / 2;
          neighbors[edge] = next;
          lengths[edge++] = Math.hypot(horizontal, dy * northSouthKm);
        }
      }
    }
  }
  return { neighbors, lengths };
}

function waterDistances(graph, start) {
  const distance = new Float64Array(routeSize).fill(Infinity);
  // Indexed binary heap, with positions so that lowered costs do not duplicate cells.
  const heap = new Int32Array(routeSize);
  const position = new Int32Array(routeSize).fill(-1);
  heap[0] = start;
  position[start] = 0;
  distance[start] = 0;
  let size = 1;

  function pushUp(cell, index) {
    while (index > 0) {
      const parent = (index - 1) >> 1;
      if (distance[heap[parent]] <= distance[cell]) break;
      heap[index] = heap[parent];
      position[heap[index]] = index;
      index = parent;
    }
    heap[index] = cell;
    position[cell] = index;
  }

  while (size > 0) {
    const cell = heap[0];
    position[cell] = -1;
    const last = heap[--size];
    if (size > 0) {
      let index = 0;
      for (let child = index * 2 + 1; child < size; child = index * 2 + 1) {
        if (child + 1 < size && distance[heap[child + 1]] < distance[heap[child]]) child++;
        if (distance[last] <= distance[heap[child]]) break;
        heap[index] = heap[child];
        position[heap[index]] = index;
        index = child;
      }
      heap[index] = last;
      position[last] = index;
    }
    for (let edge = cell * 8; edge < cell * 8 + 8; edge++) {
      const next = graph.neighbors[edge];
      if (next === -1) break;
      const candidate = distance[cell] + graph.lengths[edge];
      if (candidate < distance[next]) {
        distance[next] = candidate;
        pushUp(next, position[next] === -1 ? size++ : position[next]);
      }
    }
  }
  return distance;
}

function nearestSea(lon, lat, ocean) {
  const x = Math.round((lon - routeWest) / routeStep);
  const y = Math.round((lat - routeSouth) / routeStep);
  let best = { index: -1, km: Infinity };
  for (let row = Math.max(0, y - 6); row <= Math.min(routeHeight - 1, y + 6); row++) {
    for (let column = Math.max(0, x - 6); column <= Math.min(routeWidth - 1, x + 6); column++) {
      const index = row * routeWidth + column;
      if (!ocean(index)) continue;
      const km = distanceKm(lon, lat, routeWest + column * routeStep, routeSouth + row * routeStep);
      if (km < best.km) best = { index, km };
    }
  }
  if (best.index === -1) throw new Error(`Cannot attach ${lon},${lat} to the sea mask.`);
  return best;
}

function readInputs(weather, coordinateCsv) {
  const byPlace = new Map();
  for (const line of csvLines(coordinateCsv)) {
    const [id, name, latitude, longitude] = line.split(',');
    const lat = Number(latitude), lon = Number(longitude);
    if (byPlace.has(id) || !name || !(lat >= south && lat <= south + (height - 1) * step &&
        lon >= west && lon <= west + (width - 1) * step)) throw new Error(`Invalid buoy coordinates: ${line}`);
    byPlace.set(id, { id, name, lat, lon, usedHours: 0 });
  }

  const byTime = new Map();
  for (const line of csvLines(weather)) {
    const [id, time, ...values] = line.split(',');
    const station = byPlace.get(id);
    if (!station || values.length !== 12 || !/^2025-\d{2}-\d{2} \d{2}:00$/.test(time)) {
      throw new Error(`Unexpected observation: ${line}`);
    }
    if (!byTime.has(time)) byTime.set(time, new Map());
    const hour = byTime.get(time);
    if (hour.has(id)) throw new Error(`Duplicate buoy-hour: ${id} ${time}`);
    const v = values.map(value => {
      if (value === '') return NaN;
      const number = Number(value);
      if (!Number.isFinite(number)) throw new Error(`Invalid measurement: ${value}`);
      return number;
    });
    if (v.some(Number.isFinite)) station.usedHours++;
    const heights = v.slice(7, 10);
    if (!heights.every(Number.isFinite)) {
      if (heights.some(Number.isFinite)) qualityControl.incompleteWaveHeightTriples++;
      v.fill(NaN, 7, 10);
    } else if (heights[0] < heights[1] || heights[1] < heights[2] || heights[2] < 0) {
      qualityControl.unorderedWaveHeightTriples++;
      v.fill(NaN, 7, 10);
    }
    if (Number.isFinite(v[10]) && (v[10] <= 0 || v[10] > qualityControl.wavePeriodLimitSeconds)) {
      v[10] = NaN;
      qualityControl.rejectedWavePeriods++;
    }
    const windSpeed = v[0], windFrom = v[1] * radians, waveDirection = v[11] * radians;
    // Wind directions are bearings from which air blows. Store the vector toward which it blows.
    const windEast = windSpeed === 0 ? 0 : -windSpeed * Math.sin(windFrom);
    const windNorth = windSpeed === 0 ? 0 : -windSpeed * Math.cos(windFrom);
    hour.set(id, [windEast, windNorth, ...v.slice(2, 11), Math.sin(waveDirection), Math.cos(waveDirection)]);
  }
  const months = new Map();
  for (const time of [...byTime.keys()].sort()) {
    const key = time.slice(0, 7);
    if (!months.has(key)) months.set(key, []);
    if (byTime.get(time).size !== byPlace.size) throw new Error(`Misaligned station rows at ${time}`);
    months.get(key).push(time);
  }
  if (months.size !== 12) throw new Error('Expected all 12 months of 2025.');
  for (const [month, hours] of months) {
    const first = Date.parse(hours[0].replace(' ', 'T') + '+09:00');
    if (hours.length !== 336 || hours.some((time, index) =>
      Date.parse(time.replace(' ', 'T') + '+09:00') !== first + index * 3600000)) {
      throw new Error(`Expected 336 aligned hourly frames in ${month}.`);
    }
    const pressureField = 3;
    for (const id of byPlace.keys()) {
      const records = hours.map(time => byTime.get(time).get(id));
      for (let hour = 1; hour < records.length - 1; hour++) {
        const before = records[hour - 1][pressureField], after = records[hour + 1][pressureField];
        const current = records[hour][pressureField];
        if (Math.abs(before - after) <= 5 && Math.abs(current - (before + after) / 2) > 20) {
          records[hour][pressureField] = NaN;
          qualityControl.isolatedPressureSpikes++;
        }
      }
    }
  }
  return { byTime, months, stationInventory: [...byPlace.values()] };
}

function makeSpatialWeights(stations, cells, graph, ocean) {
  const weights = { air: new Float32Array(cells.length * stations.length), water: new Float32Array(cells.length * stations.length) };
  const nearest = { air: new Float32Array(cells.length).fill(Infinity), water: new Float32Array(cells.length).fill(Infinity) };
  function weightFor(km) {
    return Math.exp(-km / 180) / (km ** 2 + 12 ** 2);
  }
  for (let stationIndex = 0; stationIndex < stations.length; stationIndex++) {
    const station = stations[stationIndex];
    const anchor = nearestSea(station.lon, station.lat, ocean);
    const fromStation = waterDistances(graph, anchor.index);
    station.routingSnapKm = +anchor.km.toFixed(3);
    for (let i = 0; i < cells.length; i++) {
      const cell = cells[i];
      const direct = distanceKm(station.lon, station.lat, cell.lon, cell.lat);
      const water = Math.max(direct, anchor.km + fromStation[cell.routeIndex]);
      const index = i * stations.length + stationIndex;
      weights.air[index] = weightFor(direct);
      weights.water[index] = weightFor(water);
      nearest.air[i] = Math.min(nearest.air[i], direct);
      nearest.water[i] = Math.min(nearest.water[i], water);
    }
  }
  return { weights, nearest };
}

function prepareMonth(times, observations, stations) {
  const inputs = fields.map((_, field) => times.map(time =>
    Float64Array.from(stations, station => observations.get(time).get(station.id)[field])));
  const influence = inputs.map(hours => hours.map(() => new Float64Array(stations.length)));

  for (let field = 0; field < fields.length; field++) {
    const hours = inputs[field];
    for (let station = 0; station < stations.length; station++) {
      let hour = 0;
      while (hour < hours.length) {
        if (Number.isFinite(hours[hour][station])) { hour++; continue; }
        const start = hour;
        while (hour < hours.length && !Number.isFinite(hours[hour][station])) hour++;
        if (start === 0 || hour === hours.length || hour - start > 3) continue;
        const before = hours[start - 1][station], after = hours[hour][station];
        for (let gap = start; gap < hour; gap++) {
          hours[gap][station] = before + (after - before) * (gap - start + 1) / (hour - start + 1);
        }
      }
      for (let time = 0; time < hours.length; time++) {
        if (!Number.isFinite(hours[time][station])) continue;
        let distance = 4;
        for (let offset = 1; offset <= 3; offset++) {
          if ((time >= offset && !Number.isFinite(hours[time - offset][station])) ||
              (time + offset < hours.length && !Number.isFinite(hours[time + offset][station]))) {
            distance = offset;
            break;
          }
        }
        const ramp = distance / 4;
        influence[field][time][station] = ramp ** 2 * (3 - 2 * ramp);
      }
    }
  }
  return { inputs, influence };
}

function encodeChunk(start, end, monthData, weights, cells, stations, bounds) {
  const frameValues = cells.length * fields.length;
  const output = Buffer.allocUnsafe((end - start) * frameValues * 3);
  const previous = new Int16Array(frameValues);
  const activeIndices = new Uint8Array(stations.length);
  const qualities = new Float64Array(stations.length);
  const weightedValues = new Float64Array(stations.length);
  let offset = 0;
  for (let hour = start; hour < end; hour++) {
    for (let field = 0; field < fields.length; field++) {
      const [name, , scale, medium] = fields[field];
      const spatial = weights[medium];
      const values = monthData.inputs[field][hour];
      const influence = monthData.influence[field][hour];
      let activeCount = 0;
      for (let station = 0; station < stations.length; station++) {
        if (influence[station] <= 0) continue;
        activeIndices[activeCount] = station;
        qualities[activeCount] = influence[station];
        weightedValues[activeCount++] = values[station] * influence[station];
      }
      let leftDelta = 0;
      for (let cell = 0; cell < cells.length; cell++) {
        let sum = 0, total = 0;
        const startIndex = cell * stations.length;
        for (let i = 0; i < activeCount; i++) {
          const weight = spatial[startIndex + activeIndices[i]];
          total += weight * qualities[i];
          sum += weight * weightedValues[i];
        }
        const number = sum / total;
        const quantized = Math.round(number / scale);
        if (!Number.isFinite(quantized) || quantized < -32768 || quantized > 32767) {
          throw new Error(`Unencodable ${name}: hour ${hour}, cell ${cells[cell].index}, value ${number}`);
        }
        bounds[field][0] = Math.min(bounds[field][0], quantized);
        bounds[field][1] = Math.max(bounds[field][1], quantized);
        const index = field * cells.length + cell;
        const delta = quantized - previous[index];
        const residual = delta - leftDelta;
        leftDelta = delta;
        previous[index] = quantized;
        // ZigZag followed by unsigned LEB128 preserves small signed residuals in one byte.
        let packed = (residual << 1) ^ (residual >> 31);
        while (packed >= 128) {
          output[offset++] = (packed & 127) | 128;
          packed >>>= 7;
        }
        output[offset++] = packed;
      }
    }
  }
  return output.subarray(0, offset);
}

const weather = readFileSync(weatherPath);
const coordinates = readFileSync(coordinatePath);
const shoreline = readFileSync(shorelinePath);
const sha256 = data => createHash('sha256').update(data).digest('hex');
const { byTime, months, stationInventory } = readInputs(weather, coordinates);
const stations = stationInventory.filter(station => station.usedHours > 0);
const land = rasterizeLand(shoreline);
const graph = makeWaterGraph(land);
const oceanSeed = nearestSea(128, 32, index => land[index] === 0);
const oceanDistances = waterDistances(graph, oceanSeed.index);
const ocean = index => Number.isFinite(oceanDistances[index]);
const seaMask = Buffer.alloc(maskWidth * maskHeight);
for (let y = 0; y < maskHeight; y++) {
  for (let x = 0; x < maskWidth; x++) {
    const index = (y + southPadding) * routeWidth + x + westPadding;
    seaMask[y * maskWidth + x] = land[index] ? 0 : ocean(index) ? 1 : 2;
  }
}
const cells = [];
let isolatedWaterNodes = 0;
for (let y = 0; y < height; y++) {
  for (let x = 0; x < width; x++) {
    const routeIndex = (y * routeRatio + southPadding) * routeWidth + x * routeRatio + westPadding;
    const maskValue = seaMask[(y * maskWidth + x) * routeRatio];
    if (maskValue === 1) {
      cells.push({ index: y * width + x, lon: west + x * step, lat: south + y * step, routeIndex });
    } else if (maskValue === 2) {
      isolatedWaterNodes++;
    }
  }
}
console.log(`${stationInventory.length} matched buoys, ${stations.length} with values, ${cells.length} connected sea nodes, ${isolatedWaterNodes} isolated water nodes.`);
const { weights, nearest } = makeSpatialWeights(stations, cells, graph, ocean);
const fieldBounds = fields.map(() => [Infinity, -Infinity]);
const compressedMask = gzipSync(seaMask, { level: 6 });
const manifest = {
  format: 'buoy-weather-grid-v1',
  timeZone: 'Asia/Seoul',
  grid: { crs: 'EPSG:4326', west, south, width, height, stepDegrees: step, routingStepDegrees: routeStep,
    seaIndices: cells.map(cell => cell.index), isolatedWaterNodes },
  seaMask: { file: 'sea-mask.bin.bytes', width: maskWidth, height: maskHeight, stepDegrees: routeStep,
    encoding: 'uint8 row-major from southwest; 0 land, 1 open sea, 2 disconnected water', sha256: sha256(compressedMask) },
  encoding: { compression: 'gzip member per 24 hours', layout: 'hour, then field, then seaIndices order',
    sample: 'signed int16 quantized values encoded as temporal then spatial differences, ZigZag and unsigned LEB128',
    chunkReset: 'previous quantized samples zero at member start; previous temporal difference zero at each field start' },
  fields: fields.map(([name, units, scale, medium]) => ({ name, units, scale, medium })),
  provenance: {
    observations: { path: 'misc/buoy_weather_2025_aligned_14day.csv', sha256: sha256(weather) },
    buoyCoordinates: { url: 'https://data.kma.go.kr/tmeta/stn/selectStnList.do', sha256: sha256(coordinates) },
    shoreline: { title: 'GSHHG 2.3.7 full-resolution L1', url: 'https://www.soest.hawaii.edu/pwessel/gshhg/',
      download: 'https://media.githubusercontent.com/media/pelson/gshhs-unpacked/master/GSHHS_shp/f/GSHHS_f_L1.shp', sha256: sha256(shoreline) },
  },
  model: { method: 'inverse squared distance with exponential falloff', smoothingKm: 12, decayKm: 180,
    shortGapLimitHours: 3, availabilityRampHours: 4, externalBackground: null,
    maxNearestDirectBuoyKm: +Math.max(...nearest.air).toFixed(1), maxNearestWaterRouteBuoyKm: +Math.max(...nearest.water).toFixed(1) },
  qualityControl,
  stations: stationInventory,
  months: [],
};

mkdirSync(outputPath, { recursive: true });
writeFileSync(join(outputPath, manifest.seaMask.file), compressedMask);
for (const [month, times] of months) {
  const file = `${month}.grid.bytes`;
  const path = join(outputPath, file);
  const model = prepareMonth(times, byTime, stations);
  writeFileSync(path, Buffer.alloc(0));
  const chunks = [];
  const checksum = createHash('sha256');
  let byteOffset = 0;
  for (let hour = 0; hour < times.length; hour += 24) {
    const raw = encodeChunk(hour, hour + 24, model, weights, cells, stations, fieldBounds);
    const compressed = gzipSync(raw, { level: 6 });
    appendFileSync(path, compressed);
    checksum.update(compressed);
    chunks.push({ firstHour: hour, hours: 24, offset: byteOffset, bytes: compressed.length, rawBytes: raw.length });
    byteOffset += compressed.length;
  }
  manifest.months.push({ month, startKst: times[0].replace(' ', 'T') + ':00+09:00', hours: times.length,
    file, bytes: byteOffset, sha256: checksum.digest('hex'), chunks });
  console.log(`${month}: ${times.length} hours, ${(byteOffset / 1048576).toFixed(2)} MiB`);
}
manifest.fields.forEach((field, index) => {
  const [minimum, maximum] = fieldBounds[index];
  field.minimum = +(minimum * field.scale).toFixed(4);
  field.maximum = +(maximum * field.scale).toFixed(4);
});
writeFileSync(join(outputPath, 'manifest.json'), JSON.stringify(manifest, null, 2) + '\n');
