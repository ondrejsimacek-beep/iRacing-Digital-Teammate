// Import factual schedule fields from a reviewed extraction of the public iRacing PDF.
// Usage: node tools/import-season-schedule.cjs <pdf-extraction.json> <weekly-cars.json>
const fs = require('node:fs');
const path = require('node:path');
const [schedulePath, weeklyCarsPath] = process.argv.slice(2);
const { metadata, series } = JSON.parse(fs.readFileSync(schedulePath, 'utf8'));
const { categories } = JSON.parse(fs.readFileSync(weeklyCarsPath, 'utf8'));
const rotating = categories.flatMap(category =>
    category.classes.flatMap(group => group.series.filter(entry => !entry.cars)));

// This series is in the official 2026 S4 index but was missed by the November extraction.
const missingSprint = categories.find(category => category.label === 'Dirt Oval')
    ?.classes.flatMap(group => group.series).find(entry => entry.name === 'AMSOIL USAC Sprint Car 2026 - Season 4');
if (metadata.seasonYear === 2026 && metadata.seasonNumber === 4 && missingSprint &&
    !series.some(entry => entry.name === missingSprint.name)) {
    series.push({
        id: 'amsoil-usac-sprint-car',
        name: missingSprint.name,
        category: 'Dirt Oval',
        car: missingSprint.cars,
        raceFrequency: missingSprint.cadence,
        schedule: missingSprint.weeks.map(week => ({
            track: week.track,
            startDate: week.d,
            endDate: new Date(Date.parse(week.d) + 6 * 86400000).toISOString(),
            conditions: 'F:30L'
        }))
    });
}

function carClass(car) {
    const groups = [
        ['Porsche Cup', /Porsche 911 (?:GT3 )?Cup/i],
        ['GT3', /\bGT3\b/i],
        ['GT4', /\bGT4\b/i],
        ['GTP (IMSA Vintage)', /Nissan GTP ZX-T/i],
        ['GTP', /\bGTP\b|Ferrari 499P|BMW M Hybrid V8|Valkyrie AMR-LMH/i],
        ['LMP2', /Dallara P217|HPD ARX-01c/i],
        ['LMP3', /Ligier JS P320/i],
        ['TCR', /\bTCR\b/i],
        ['GT1', /\bGT1\b/i],
        ['GT2', /\bGT2\b/i],
        ['GTE', /\bGTE\b|Corvette C8\.R/i],
        ['Mazda MX-5', /Mazda MX-5/i],
        ['Toyota GR86', /Toyota GR86/i],
        ['F4', /FIA F4|Formula 4/i],
        ['F3', /Dallara F3/i],
        ['Super Formula', /Super Formula SF23/i],
        ['Super Formula Lights', /Super Formula Lights|Dallara 324/i],
        ['IndyCar', /Dallara IR18|Dallara DW12/i],
        ['Indy NXT', /Dallara IL-15/i],
        ['NASCAR Cup Next Gen', /NASCAR Cup Series Next Gen/i],
        ['NASCAR Truck', /NASCAR Truck/i],
        ['NASCAR O’Reilly', /NASCAR O'Reilly/i],
        ['NASCAR Gen 4', /Gen 4 (Chevrolet|Ford)/i],
        ['NASCAR Legends', /NASCAR Legends/i],
        ['ARCA', /^ARCA\b/i],
        ['Late Model Stock', /^Late Model Stock/i],
        ['Super Late Model', /^Super Late Model/i],
        ['Dirt Midget', /^Dirt Midget/i],
        ['Rallycross', /VW Beetle|Ford Fiesta RS WRC|Subaru WRX STI/i]
    ];
    return (groups.find(([, pattern]) => pattern.test(car)) || [car])[0];
}

// Each rule is tied to the wording in the published schedule and its expected UTC
// weekday. Rounds which no longer match the wording still appear with date ranges.
const weekendSlots = new Map([
    ['Races Friday at 19 GMT, Saturday at 7 GMT, Sunday at 18 GMT', [5, [19], [7], [18]]],
    ['Races Saturdays 9 and 19 GMT and Sundays 17 GMT', [6, [9, 19], [17]]],
    ['Races every other Saturday at 4 & 15 GMT and Sunday at 0 GMT, 20 GMT', [6, [4, 15], [0, 20]]],
    ['Races every other Saturday at 7, 18 GMT and Sunday at 14 GMT', [6, [7, 18], [14]]],
    ['Races every other Saturday at 2, 7, 18 GMT and Sunday at 14 GMT', [6, [2, 7, 18], [14]]],
    ['Races on Saturday at 1 & 13 GMT', [6, [1, 13]]],
    ['Races on Saturday at 7 & 17:00 GMT & Sunday at 0 & 13 GMT', [6, [7, 17], [0, 13]]]
]);

// The PDF wraps these durations onto two lines, so the extraction drops the number.
const season4TimedRaces = new Map([
    ['Production Endurance Challenge', 120],
    ['GT Endurance Series by Simucube', 180],
    ['IMSA Michelin Pilot Challenge', 120],
    ['IMSA Sportscar Endurance Challenge', 120],
    ['Global Endurance Tour', 360],
    ['IMSA Endurance Series', 160],
    ['LMP3 Trophy', 20],
    ['IMSA iRacing Series by GO Fast', 45]
]);

function duration(entry, round, weekly) {
    const feature = /\bF:(\d+)L\b/i.exec(round.conditions || '');
    const extractedLaps = /\b(\d+) laps\s*$/i.exec(round.conditions || '');
    if (feature) return { RaceLaps: Number(feature[1]), FeatureRace: true };
    if (round.durationLaps) return { RaceLaps: round.durationLaps };
    if (round.durationMins) return { RaceMinutes: round.durationMins };
    if (extractedLaps) return { RaceLaps: Number(extractedLaps[1]) };
    const weeklyLaps = /^(\d+) laps$/.exec(weekly ? weekly.len || '' : '');
    if (weeklyLaps) return { RaceLaps: Number(weeklyLaps[1]) };
    if (metadata.seasonYear === 2026 && metadata.seasonNumber === 4 && season4TimedRaces.has(entry.name))
        return { RaceMinutes: season4TimedRaces.get(entry.name) };
    if (entry.name === 'Formula A - Cosworth Cup Grand Prix' && round.startDate.startsWith('2026-12-01'))
        return { RaceLaps: 34 };
    return {};
}

function recurringStart(cadence) {
    const frequency = cadence.split('|')[0].trim();
    const minutes = [...frequency.matchAll(/:(\d{2})\b/g)].map(match => Number(match[1]));
    if (/every (?:30|thirty) min|^Races at :15 and :45$/i.test(frequency)) {
        if (minutes.includes(15) && minutes.includes(45)) return { RepeatMinutes: 30, StartOffsetMinutes: 15 };
        if (minutes.includes(0) || /on the hour/i.test(frequency)) return { RepeatMinutes: 30 };
    }
    const minute = minutes[0] ?? (/half past/i.test(frequency) ? 30 : 0);
    if (/\b(odd|even) 2 hours\b/i.test(frequency))
        return { RepeatMinutes: 120, StartOffsetMinutes: minute + (/odd/i.test(frequency) ? 60 : 0) };
    if (/every hour\b|\bhourly\b/i.test(frequency) &&
        (minutes.length || /(?:top of the|on the) hour|half past|hourly on the 00/i.test(frequency)))
        return { RepeatMinutes: 60, StartOffsetMinutes: minute };
    return {};
}

const rows = [];
const ids = new Set();
for (const entry of series) {
    const name = entry.name
        .replace(/\s*-\s*\d{4} Season(?: \d)?(?=\s*(?:-?\s*(?:Fixed|Open))?$)/, '')
        .replace(/\b(Fixed|Open)\s*(?:-\s*)?\1$/i, '$1');
    const rotation = rotating.find(candidate => candidate.name === name);
    for (const round of entry.schedule) {
        const first = round.startDate.slice(0, 10);
        const last = round.endDate.slice(0, 10);
        const id = `season-${metadata.seasonYear}s${metadata.seasonNumber}-${entry.id}-${first}`;
        if (ids.has(id)) throw new Error('Duplicate round: ' + id);
        ids.add(id);
        const weekly = rotation && rotation.weeks.find(week => week.d === first);
        const models = weekly && weekly.car ? weekly.car : entry.car;
        const cars = models && !models.startsWith('See race week') ?
            models.split(/,\s*/).filter(Boolean).map(car => car.replace(/ -$/, '').trim()) : [];
        const track = weekly ? weekly.track : round.track;
        const cadence = entry.raceFrequency || '';
        const tags = [entry.category];
        if (/Endurance|IMSA Michelin Pilot Challenge/i.test(name)) tags.push('Endurance');
        if (/SCCA Runoffs/i.test(name)) tags.push('Special Events');
        const race = { Id: id, Name: name, Track: track, Cars: [...new Set(cars)],
            CarClasses: [...new Set(cars.map(carClass))], Categories: tags, FirstDate: first, LastDate: last,
            SeasonRound: true, Cadence: cadence, ...duration(entry, round, weekly), ...recurringStart(cadence) };
        const slot = weekendSlots.get(cadence);
        const startDay = new Date(first + 'T00:00:00Z');
        if (slot && startDay.getUTCDay() === slot[0]) {
            slot.slice(1).forEach((hours, offset) => hours.forEach(hour => {
                const start = new Date(startDay.getTime() + (offset * 24 + hour) * 3600000);
                rows.push({ ...race, Id: id + '-' + start.toISOString().slice(0, 13),
                    StartUtc: start.toISOString().replace('.000Z', 'Z') });
            }));
        } else {
            rows.push(race);
        }
    }
}
if (series.length < 100 || ids.size < 1000) throw new Error('Incomplete season extraction.');
const output = path.join(__dirname, '..', 'season-schedule.json');
fs.writeFileSync(output, '[\n' + rows.map(row => '  ' + JSON.stringify(row)).join(',\n') + '\n]\n');
console.log(`${metadata.season}: ${series.length} series, ${ids.size} rounds, ${rows.length} calendar entries.`);
