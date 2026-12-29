import { Pipe, PipeTransform } from '@angular/core';

/**
 * The end of an id, for tables. The end is used because ids created close
 * together start with the same characters. Show the full id on hover.
 */
@Pipe({ name: 'shortId' })
export class ShortIdPipe implements PipeTransform {
  transform(id: string): string {
    return `…${id.slice(-8)}`;
  }
}
