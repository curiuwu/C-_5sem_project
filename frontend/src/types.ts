export type Role='Client'|'Moderator'|'Admin'; export type Kind='Desk'|'MeetingRoom';
export interface User { id:string; email:string; displayName:string; role:Role }
export interface Resource { id:number; spaceId:number; name:string; kind:Kind; capacity:number; hourlyRateKopecks:number; isActive:boolean; x:number; y:number; width:number; height:number; rotation:number; tableId?:number|null; tableName?:string|null; seatNumber?:number|null }
export interface Space { id:number; name:string; kind:'OpenSpace'|'MeetingRoom'; description:string; capacity:number; amenities:string[]; imageUrl:string; minHourlyRateKopecks:number; resources:Resource[] }
export interface Booking { id:number; resourceId:number; resourceName:string; spaceId:number; spaceName:string; startUtc:string; endUtc:string; totalKopecks:number; status:'Confirmed'|'Cancelled'|'Completed'; canCancel:boolean }
export interface Settings { timeZone:string; opensAt:string; closesAt:string; stepMinutes:number; minDurationMinutes:number; maxDurationMinutes:number; advanceDays:number; currency:string }
export interface Availability { resources:{resourceId:number;status:'Available'|'Occupied'|'Unavailable'}[] }
