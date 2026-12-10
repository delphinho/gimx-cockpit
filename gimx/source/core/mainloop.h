/*
 * mainloop.h
 *
 *  Created on: 4 déc. 2012
 *      Author: matlo
 Modified for GIMX Cockpit (2026-12-10): see gimx/README.md of https://github.com/delphinho/gimx-cockpit
 */

#ifndef MAINLOOP_H_
#define MAINLOOP_H_

#include <gimx.h>

void set_done();
int get_done();
/*
 * Stop the main loop because of a connection error (not a user request).
 * The reason is printed with a timestamp and gimx exits with an error status,
 * so that a watchdog can restart it.
 */
void set_done_error(const char * reason);
e_gimx_status mainloop();

#endif /* MAINLOOP_H_ */
