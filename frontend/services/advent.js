import request, { getFullUrl } from "../lib/request";

// asOf (yyyy-mm-dd) is a read-only staff preview of another December day; the backend ignores it for everyone else.
export const getAdventCalendar = ({ asOf } = {}) =>
  request('GET', getFullUrl('advent', '/v1/calendar' + (asOf ? '?asOf=' + encodeURIComponent(asOf) : ''))).then(r => r.data);

export const claimAdventDay = () => request('POST', getFullUrl('advent', '/v1/claim')).then(r => r.data);

// Thumbnail URL per asset id, for item rewards.
export const getItemThumbnails = (assetIds) => assetIds.length === 0 ? Promise.resolve({}) :
  request('GET', getFullUrl('thumbnails', '/v1/assets?assetIds=' + assetIds.join(',') + '&size=420x420&format=png'))
    .then(r => Object.fromEntries(r.data.data.map(t => [t.targetId, t.imageUrl])));

// The backend's error message, or a generic one.
export const errorText = (e) => e?.response?.data?.errors?.[0]?.message || e?.message || 'Something went wrong.';
