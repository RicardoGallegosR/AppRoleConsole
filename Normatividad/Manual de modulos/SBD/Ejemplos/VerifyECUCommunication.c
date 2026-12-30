/*******************************************************************************
********************************************************************************
**
**  Copyright(c) 2022, Alliance for Automotive Innovation
**  Used only under license from the Alliance for Automotive Innovation. All Rights Reserved.
**
**  Project:  J1699-5
**  FileName: VerifyECUCommunication.c
**  Author:   EnGenius
**  Date:     2/25/2022
**  Email:    <support@autosinnovate.org>
**
**  Purpose:  SAE J1699-5 Vehicle OBD II Compliance Test Cases Source Code.
**            This source code is intended to run the tests described in
**            the SAE J1699-5 document in an automated manner, when compiled
**            and used with an SAE J2534-compatible pass-thru device.
**
**            File j1699.c contains information on building and running this test.
**
**  Description:
**
**  Modifications:  03/13/2023  Initial Version
**
********************************************************************************
*******************************************************************************/

#include <stdio.h>    // C Library input and output declarations
#include <stdlib.h>   // C Library general function declarations
#include <time.h>     // C Library time and date declarations
#include <windows.h>  // Windows API declarations
#include "j2534.h"    // j1699 project j2534 declarations
#include "j1699.h"    // j1699 project general declarations


// Variables
BOOL gbVerifyLink;   // flag to indicate ResetSIDResponseData (called by RequestSID) should not clear all pid supported pids


/*******************************************************************************
**
**  Function:  VerifyECUCommunication
**
**  Purpose:   Check if link remained active.
**
*******************************************************************************/
STATUS VerifyECUCommunication ( void )
{
	REQ_MSG  stReqMsg;
	BYTE     EcuIdx = 0;
	BYTE     EcuRespCnt = 0;
	BYTE     ReqCnt = 0;
	STATUS   RetCode = PASS;


	Log ( INFORMATION, SCREENOUTPUTON, LOGOUTPUTON, NO_PROMPT,
	      "Verify Link Active\n" );

	gbIgnoreUnsupported = TRUE;
	gbDetermineProtocol = TRUE;
	gbVerifyLink = TRUE;

	do
	{
		// Check if PID $F400 supported
		stReqMsg.SID      = 0x22;
		stReqMsg.NumIds   = 1;
		stReqMsg.u.DID[0] = 0xF810;
		RetCode =  RequestSID ( &stReqMsg, REQ_MSG_NORMAL );
		if ( RetCode != FAIL )
		{
			for ( EcuIdx = 0, EcuRespCnt = 0;
			      EcuIdx < gNumOfECUs ||
			      EcuIdx < gNumOfECUsResp;
			      EcuIdx++ )
			{
				if ( gstResponse[EcuIdx].bLinkActive == TRUE )
				{
					// We've found an OBD supported protocol
					Log ( INFORMATION, SCREENOUTPUTON, LOGOUTPUTON, NO_PROMPT,
					      "ECU %X  Link Active on OBD %s protocol\n",
					      GetEcuId ( EcuIdx ),
					      gstProtocolList[gProtocolIdx].Name );
					EcuRespCnt++;
				}
				else
				{
					// If ECU ID is not setup ($00 - user entered more ECUs than actually respond), don't print
					if ( GetEcuId ( EcuIdx ) != 0X00000000 &&
					     gstResponse[EcuIdx].NAKCode == 0x00 )
					{
						Log ( INFORMATION, SCREENOUTPUTON, LOGOUTPUTON, NO_PROMPT,
						      "ECU %X  No Response!\n",
						      GetEcuId ( EcuIdx ) );
					}
				}
			}

			if ( RetCode == RETRY )
			{
				ReqCnt++;
			}
		}
		else  // if RetCode equals FAIL
		{
			ReqCnt++;
			Sleep ( 200 );
		}
	}
	while ( RetCode == RETRY && ReqCnt < 6 );

	gbIgnoreUnsupported = FALSE;
	gbDetermineProtocol = FALSE;
	gbVerifyLink = FALSE;

	if ( ReqCnt >= 6 )
	{
		Log ( FAILURE, SCREENOUTPUTON, LOGOUTPUTON, NO_PROMPT,
		      "Maximum number of Request retries\n" );
	}

	// Verify that all controllers responded.
	if ( EcuRespCnt == gUserNumOfECUs )
	{
		Log ( INFORMATION, SCREENOUTPUTON, LOGOUTPUTON, NO_PROMPT,
		      "Link Active\n" );
		return PASS;
	}
	else
	{
		Log ( FAILURE, SCREENOUTPUTON, LOGOUTPUTON, NO_PROMPT,
		      "Incorrect number of responses to PID $F810 request (%d responses, %d expected)!\n",
		      EcuRespCnt,
		      gUserNumOfECUs );

		return FAIL;
	}
}
