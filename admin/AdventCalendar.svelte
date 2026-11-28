<script lang="ts">
	import Main from "../components/templates/Main.svelte";
	import request from "../lib/request";
	import * as rank from "../stores/rank";

	interface AdventDay {
		day: number;
		robux: number;
		assetId: number | null;
		assetName: string | null;
		claims: number;
	}

	let allowed = false;
	let year = new Date().getUTCFullYear();
	let today = 0;
	let days: AdventDay[] = [];
	let loading = false;
	let busy = false;
	let errorMessage = "";
	let successMessage = "";

	let editingDay: number | null = null;
	let reward = "robux";
	let robux = 25;
	let assetId: number;

	async function load() {
		loading = true;
		try {
			const data = (await request.get<{ year: number; today: number; days: AdventDay[] }>(`/advent?year=${year}`)).data;
			days = data.days;
			today = data.today;
		} catch (e) {
			errorMessage = "Could not load the calendar: " + e.message;
		} finally {
			loading = false;
		}
	}

	rank.promise.then(async () => {
		allowed = rank.is("owner") || rank.hasPermission("ManagePromocodes");
		if (allowed) await load();
	}).catch(e => errorMessage = e.message);

	function startEdit(d: AdventDay) {
		errorMessage = "";
		successMessage = "";
		editingDay = d.day;
		reward = d.assetId ? "item" : "robux";
		robux = d.robux || 25;
		assetId = d.assetId ?? undefined;
	}

	async function save(d: AdventDay) {
		if (busy) return;
		errorMessage = "";
		successMessage = "";
		if ((reward === "robux" && (!Number.isInteger(robux) || robux < 1 || robux > 10000000)) ||
			(reward === "item" && (!Number.isSafeInteger(assetId) || assetId < 1))) {
			errorMessage = "Enter 1–10,000,000 Robux or a local item ID.";
			return;
		}
		busy = true;
		try {
			await request.post(`/advent/${year}/${d.day}`, { robux: reward === "robux" ? robux : 0, assetId: reward === "item" ? assetId : null });
			successMessage = `December ${d.day} saved.`;
			editingDay = null;
			await load();
		} catch (e) {
			errorMessage = e.message;
		} finally {
			busy = false;
		}
	}

	async function clear(d: AdventDay) {
		if (busy || !confirm(`Remove the reward for December ${d.day}?`)) return;
		errorMessage = "";
		successMessage = "";
		busy = true;
		try {
			await request.post(`/advent/${year}/${d.day}/clear`);
			successMessage = `December ${d.day} cleared.`;
			await load();
		} catch (e) {
			errorMessage = e.message;
		} finally {
			busy = false;
		}
	}

	$: setCount = days.filter(d => d.robux > 0 || d.assetId).length;
	$: totalRobux = days.reduce((sum, d) => sum + d.robux, 0);
	const pad = (n: number) => String(n).padStart(2, "0");
</script>

<svelte:head>
	<title>Advent Calendar</title>
</svelte:head>

<Main>
	<h1>Advent Calendar</h1>
	{#if errorMessage}
		<p class="text-danger" role="alert">{errorMessage}</p>
	{/if}
	{#if successMessage}
		<p class="text-success" role="status">{successMessage}</p>
	{/if}
	{#if allowed}
		<section class="card card-body mb-4">
			<p class="mb-2">
				Players see the calendar on their home page from <b>December 1 to 25</b>. One door opens each day at <b>midnight UTC</b> (1 am in Europe in winter),
				and each Discord account can open each day once (a main and its alt share one gift). Days not set yet show "Soon…" to players.
			</p>
			<p class="mb-2">
				Items: use the <b>local item ID</b> (not the Roblox ID) of an approved, non-limited wearable item, like promo codes.
				Players never see a reward before they open it. A day can't be changed once someone has opened it.
			</p>
			<p class="mb-0">
				<label for="advent-year">Year</label>
				<input id="advent-year" class="form-control d-inline-block w-auto ms-2" type="number" min="2026" max="2100" bind:value={year} on:change={load} />
				<span class="ms-3">{setCount} of 25 days set · {totalRobux.toLocaleString()} Robux per player in total</span>
			</p>
		</section>

		{#if loading}
			<p role="status">Loading…</p>
		{:else}
			<div class="table-responsive">
				<table class="table align-middle">
					<caption>Reward for each December day</caption>
					<thead>
						<tr><th scope="col">Day</th><th scope="col">Reward</th><th scope="col">Opened by</th><th scope="col">Action</th></tr>
					</thead>
					<tbody>
						{#each days as d (d.day)}
							<tr class:table-active={d.day === today}>
								<th scope="row">December {d.day}{d.day === today ? " (today)" : ""}{d.day === 25 ? " ⭐" : ""}</th>
								{#if editingDay === d.day}
									<td colspan="2">
										<div class="d-flex flex-wrap gap-2 align-items-center">
											<select class="form-select w-auto" bind:value={reward} aria-label={`Reward type for December ${d.day}`}>
												<option value="robux">Robux</option>
												<option value="item">Item</option>
											</select>
											{#if reward === "robux"}
												<input class="form-control w-auto" type="number" min="1" max="10000000" step="1" bind:value={robux} aria-label="Robux amount" />
											{:else}
												<input class="form-control w-auto" type="number" min="1" step="1" placeholder="Local item ID" bind:value={assetId} aria-label="Local item ID" />
											{/if}
										</div>
									</td>
									<td class="text-nowrap">
										<button class="btn btn-sm btn-success" type="button" disabled={busy} on:click={() => save(d)}>Save</button>
										<button class="btn btn-sm btn-outline-secondary" type="button" disabled={busy} on:click={() => editingDay = null}>Cancel</button>
									</td>
								{:else}
									<td>
										{#if d.assetId}
											<a href={`/catalog/${d.assetId}/--`} target="_blank" rel="noopener noreferrer">{d.assetName ?? `Item ${d.assetId}`}</a> <span class="text-muted">(item {d.assetId})</span>
										{:else if d.robux > 0}
											{d.robux.toLocaleString()} Robux
										{:else}
											<span class="text-muted">Not set</span>
										{/if}
									</td>
									<td>{d.claims.toLocaleString()} player{d.claims === 1 ? "" : "s"}</td>
									<td class="text-nowrap">
										<button class="btn btn-sm btn-outline-primary" type="button" disabled={busy || d.claims > 0} title={d.claims > 0 ? "Already opened by players" : ""} on:click={() => startEdit(d)}>{d.robux || d.assetId ? "Change" : "Set"}</button>
										<button class="btn btn-sm btn-outline-danger" type="button" disabled={busy || d.claims > 0 || !(d.robux || d.assetId)} on:click={() => clear(d)}>Clear</button>
										<a class="btn btn-sm btn-outline-secondary" href={`/home?adventPreview=${year}-12-${pad(d.day)}`} target="_blank" rel="noopener noreferrer">Preview</a>
									</td>
								{/if}
							</tr>
						{/each}
					</tbody>
				</table>
			</div>
			<p class="text-muted">"Preview" opens your home page as it would look on that day (only you see it, and nothing can be opened there).</p>
		{/if}
	{:else}
		<p>You need the ManagePromocodes permission to manage the advent calendar.</p>
	{/if}
</Main>
