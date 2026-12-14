(async () => {

	const patchMaps = [
		{ name: "arr", maps: [
			"middlelanoscea", "lowerlanoscea", "easternlanoscea", "westernlanoscea", "upperlanoscea", "outerlanoscea",
			"westernthanalan", "centralthanalan", "easternthanalan", "southernthanalan", "northernthanalan",
			"centralshroud", "eastshroud", "southshroud", "northshroud",
			"coerthascentralhighlands", "mordhona"
		]},
		{ name: "hw", maps: [
			"coerthaswesternhighlands", "theseaofclouds", "azyslla",
			"thedravanianforelands", "thedravanianhinterlands", "thechurningmists"
		]},
		{ name: "sb", maps: [
			"thefringes", "thepeaks", "thelochs",
			"therubysea", "yanxia", "theazimsteppe"
		]},
		{ name: "shb", maps: [
			"lakeland", "kholusia", "amharaeng",
			"ilmheg", "theraktikagreatwood", "thetempest"
		]},
		{ name: "ew", maps: [
			"labyrinthos", "thavnair", "garlemald",
			"marelamentorum", "elpis", "ultimathule"
		]},
		{ name: "dt", maps: [
			"urqopacha", "kozamauka", "yaktel",
			"shaaloani", "heritagefound", "livingmemory"
		]},
	]
	const mapPatch = {}
	patchMaps.forEach(patch => {
		patch.maps.forEach(map => {
			mapPatch[map] = patch.name
		})
	})

	const url = document.head.querySelector('script[src]').src
	const source = await (await fetch(url)).text()
	const pattern = /expansion:/

	// Load Acorn
	const { parse } = await import(
		'https://cdn.jsdelivr.net/npm/acorn@8/+esm'
	)

	const ast = parse(source, { ecmaVersion: 'latest', sourceType: 'module' })

	const match = pattern.exec(source)
	if (!match) throw new Error('Pattern not found')

	const declaration = ast.body.find(node =>
		node.type === 'VariableDeclaration' &&
		node.kind === 'const' &&
		node.start <= match.index &&
		node.end > match.index
	)

	if (!declaration) throw new Error('Containing const declaration not found')

	// Evaluate each initializer and collect the values
	const results = {}

	for (const item of declaration.declarations) {
		if (item.id.type !== 'Identifier') continue

		const name = item.id.name
		const expression = source.slice(item.init.start, item.init.end)

		let value = null
		try {
			value = new Function(`return (${expression});`)()
		} catch (e) {
			console.warn(`Could not evaluate ${name}:`, e)
		}

		if (value == null) continue
		if (typeof(value) != "object") continue
		if (!value.hasOwnProperty("expansion")) continue

		const mapName = value.name.toLowerCase()
		const patch = mapPatch[mapName.replaceAll(/[^a-zA-Z]/g, "")]
		if (!results.hasOwnProperty(patch)) {
			results[patch] = {}
		}
		results[patch][mapName] = {
			marks: value.A.map(x => x.name),
			points: value.points.map(x => {
				return {id: x.id, x: x.x, y: x.y}
			}),
		}
	}

	const formatPoint = (point) => {
		const x = point.x.toFixed(2).padStart(5, ' ')
		const y = point.y.toFixed(2).padStart(5, ' ')
		return `{ "id": ${point.id}, "x": ${x}, "y": ${y} }`
	}

	const jsonContent = patchMaps
		.map(patch => patch.name)
		.flatMap(patchName => {
			const mapsJson = Object.keys(results[patchName])
				.flatMap(mapName => {
					const mapData = results[patchName][mapName]
					const pointsJson = mapData
						.points
						.map(point => `\t\t${formatPoint(point)}`)
						.join(",\n")
					return [
						`"${mapName}": {`,
						`\t"marks": [${mapData.marks.map(mark => `"${mark.toLowerCase()}"`).join(",")}],`,
						`\t"points": [`,
						`${pointsJson}`,
						`\t]`,
						`}`,
					].join("\n")
				})
				.join(",\n")
				.split("\n")
				.map(line => `\t${line}`)
				.join("\n")
			return [
				`"${patchName}": {`,
				`${mapsJson}`,
				`}`,
			].join("\n")
		})
		.join(",\n")
		.split("\n")
		.map(line => `\t${line}`)
		.join("\n")

	const fullJson = [
		`{`,
		`${jsonContent}`,
		`}`,
	]
		.join("\n")

	// console.log('Extracted objects:', results)
	console.log(fullJson)
})()
