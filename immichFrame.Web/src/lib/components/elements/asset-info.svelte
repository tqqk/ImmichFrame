<script lang="ts">
	import * as api from '$lib/index';
	import { type AlbumResponseDto, type AssetResponseDto, type IWeather } from '$lib/immichFrameApi';
	import { format } from 'date-fns';
	import * as locale from 'date-fns/locale';
	import { configStore } from '$lib/stores/config.store';
	import { clientIdentifierStore } from '$lib/stores/persist.store';
	import Icon from './icon.svelte';
	import { mdiCalendar, mdiMapMarker, mdiAccount, mdiText, mdiImageAlbum, mdiTag } from '@mdi/js';

	interface Props {
		asset: AssetResponseDto;
		albums: AlbumResponseDto[];
		showLocation: boolean;
		showPhotoLocationWeather?: boolean;
		showPhotoDate: boolean;
		showImageDesc: boolean;
		showPeopleDesc: boolean;
		showTagsDesc: boolean;
		showAlbumName: boolean;
		split: boolean;
	}

	let {
		asset,
		albums,
		showLocation,
		showPhotoLocationWeather = false,
		showPhotoDate,
		showImageDesc,
		showPeopleDesc,
		showTagsDesc,
		showAlbumName,
		split,
	}: Props = $props();

	let locationWeather = $state<IWeather | null>(null);
	let weatherRequestId = 0;

	const weatherIconId = $derived.by(() => {
		if (!locationWeather?.iconId) return null;
		const firstId = locationWeather.iconId.split(',')[0].trim();
		return firstId || null;
	});

	$effect(() => {
		const enabled = showLocation && showPhotoLocationWeather;
		const lat = asset.exifInfo?.latitude;
		const lon = asset.exifInfo?.longitude;
		const assetId = asset.id;
		const clientIdentifier = $clientIdentifierStore;

		const hasGps =
			lat !== null &&
			lat !== undefined &&
			lon !== null &&
			lon !== undefined &&
			Number.isFinite(lat) &&
			Number.isFinite(lon);

		// Always clear previous photo's weather immediately so it never flashes on a new photo
		locationWeather = null;
		const requestId = ++weatherRequestId;
		void assetId;

		if (!enabled || !hasGps) {
			return;
		}

		let cancelled = false;
		let requestInProgress = false;

		const roundedLat = hasGps ? Math.round(lat * 20) / 20 : null;
		const roundedLon = hasGps ? Math.round(lon * 20) / 20 : null;

		const refreshWeather = async () => {
			if (cancelled || requestInProgress) return;
			requestInProgress = true;

			try {
				const response = await api.getWeatherAtLocation({
					lat: roundedLat!,
					lon: roundedLon!,
					clientIdentifier
				});
				if (cancelled || requestId !== weatherRequestId) return;
				if (response.status === 200 && response.data) {
					locationWeather = response.data;
				}
			} catch {
				// Failure case: silently omit weather and leave location unchanged
			} finally {
				requestInProgress = false;
			}
		};

		void refreshWeather();
		const weatherInterval = setInterval(() => void refreshWeather(), 10 * 60 * 1000);

		return () => {
			cancelled = true;
			clearInterval(weatherInterval);
		};
	});

	function formatLocation(format: string, city?: string, state?: string, country?: string) {
		const locationParts: Array<string> = [];

		format.split(',').forEach((part) => {
			const trimmedPart = part.trim().toLowerCase();
			if (trimmedPart === 'city' && city) {
				locationParts.push(city);
			} else if (trimmedPart === 'state' && state) {
				locationParts.push(state);
			} else if (trimmedPart === 'country' && country) {
				locationParts.push(country);
			}
		});

		return Array.from(locationParts).join(', ');
	}
	let assetDate = $derived(asset.exifInfo?.dateTimeOriginal);
	let desc = $derived(asset.exifInfo?.description ?? '');
	let time = $derived(assetDate ? new Date(assetDate) : null);
	const selectedLocale = $configStore.language;

	const localeToUse =
		(selectedLocale && locale[selectedLocale as keyof typeof locale]) || locale.enUS;
	let formattedDate = $derived(
		time
			? format(time, $configStore.photoDateFormat ?? 'dd.MM.yyyy', { locale: localeToUse })
			: null
	);
	let location = $derived(
		formatLocation(
			$configStore.imageLocationFormat ?? 'City,State,Country',
			asset.exifInfo?.city ?? '',
			asset.exifInfo?.state ?? '',
			asset.exifInfo?.country ?? ''
		)
	);
	let availablePeople = $derived(asset.people?.filter((x) => x.name));
	let availableTags = $derived(asset.tags?.filter((x) => x.name));
</script>

{#if showPhotoDate || showLocation || showImageDesc || showPeopleDesc || showTagsDesc || showAlbumName}
	<div
		id="imageinfo"
		class="immichframe_image_metadata absolute bottom-0 right-0 z-100 text-frame-primary p-1 text-right
		{$configStore.style == 'solid' ? 'bg-frame-secondary rounded-tl-2xl' : ''}
		{$configStore.style == 'transition' ? 'bg-linear-to-l from-frame-secondary from-0% pl-10' : ''}
		{$configStore.style == 'blur' ? 'backdrop-blur-lg rounded-tl-2xl' : ''}	"
	>
		{#if showPhotoDate && formattedDate}
			<p id="photodate" class="info-item">
				<Icon path={mdiCalendar} class="info-icon" />
				<span class="info-text" class:short-text={split}>{formattedDate}</span>
			</p>
		{/if}
		{#if showImageDesc && desc}
			<p id="imagedescription" class="info-item">
				<Icon path={mdiText} class="info-icon" />
				<span class="info-text" class:short-text={split}>{desc}</span>
			</p>
		{/if}
		{#if showAlbumName && albums && albums.length > 0}
			<p id="imagealbums" class="info-item">
				<Icon path={mdiImageAlbum} />
				<span class="info-text" class:short-text={split}>{albums.map((x) => x.albumName).join(', ')}</span>
			</p>
		{/if}
		{#if showPeopleDesc && availablePeople && availablePeople.length > 0}
			<p id="peopledescription" class="info-item">
				<Icon path={mdiAccount} />
				<span class="info-text" class:short-text={split}>{availablePeople.map((x) => x.name).join(', ')}</span>
			</p>
		{/if}
		{#if showTagsDesc && availableTags && availableTags.length > 0}
			<p id="tagsdescription" class="info-item">
				<Icon path={mdiTag} />
				<span class="info-text" class:short-text={split}>{availableTags.map((x) => x.name).join(', ')}</span>
			</p>
		{/if}
		{#if showLocation && location}
			<p id="imagelocation" class="info-item">
				<Icon path={mdiMapMarker} />
				<span class="info-text" class:short-text={split}>{location}</span>
			</p>
			{#if showPhotoLocationWeather && locationWeather}
				<p
					id="photolocationweather"
					class="info-item photo-location-weather"
					class:short-text={split}
				>
					{#if $configStore.weatherIconUrl && weatherIconId}
						<img
							src={$configStore.weatherIconUrl.replace(
								'{IconId}',
								encodeURIComponent(weatherIconId)
							)}
							class="photo-location-weather-icon"
							alt={locationWeather.description ?? ''}
						/>
					{/if}
					{#if locationWeather.temperature !== null && locationWeather.temperature !== undefined}
						<span class="photo-location-weather-temp">
							{locationWeather.temperature.toFixed(1)}<span class="photo-location-weather-unit"
								>{locationWeather.unit ?? '°'}</span
							>
						</span>
					{/if}
					{#if $configStore.showWeatherDescription && locationWeather.description}
						<span class="photo-location-weather-desc info-text" class:short-text={split}>
							{locationWeather.description}
						</span>
					{/if}
				</p>
			{/if}
		{/if}
	</div>
{/if}

<style>
	.info-item {
		display: flex;
		align-items: center;
		gap: 0.5rem;
		margin: 0.2rem 0.5rem;
	}
	.info-text {
		max-width: 40vw;
		overflow: hidden;
		text-wrap: nowrap;
		text-overflow: ellipsis;
	}
	.short-text {
		max-width: 22vw;
	}
	.photo-location-weather {
		justify-content: flex-end;
		gap: 0.35rem;
		font-size: 0.9em;
		opacity: 0.9;
		margin-top: 0;
	}
	.photo-location-weather-icon {
		width: 1.5em;
		height: 1.5em;
		object-fit: contain;
		flex-shrink: 0;
	}
	.photo-location-weather-temp {
		white-space: nowrap;
		flex-shrink: 0;
	}
	.photo-location-weather-desc {
		white-space: nowrap;
	}
</style>
