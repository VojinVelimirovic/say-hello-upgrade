import { useEffect, useRef, useState } from "react";
import { HubConnectionBuilder, LogLevel } from "@microsoft/signalr";
import { useAllMessagesInChatRoom } from "./useAllMessagesInChatRoom";
import { useChat } from "../../../context/UserContext";
import { getValidAccessToken } from "../../../services/authService";
import toast from "react-hot-toast";
import { useGroup } from "../../../context/GroupContext";
import { markConversationRead } from "../../../services/apiMessage";

function addUniqueMessages(existingMessages, newMessages) {
  const existingIds = new Set(existingMessages.map((msg) => msg.messageId));
  return [
    ...existingMessages,
    ...newMessages.filter((msg) => !existingIds.has(msg.messageId)),
  ];
}

export function useSignalR(chatRoom, receiverId) {
  const { user, userInChat } = useChat();
  const { type, from } = userInChat;
  const senderId = type.userId;
  const {
    mutate: RefetchMessages,
    isLoading,
    error: fetchError,
  } = useAllMessagesInChatRoom(from);

  const [messages, setMessages] = useState([]);
  const [error, setError] = useState(null);
  const [connecting, setConnecting] = useState(false);
  const connectionRef = useRef(null);
  const { setRefetchChats } = useChat();
  const { setGroupJoinedOrLeft } = useGroup();

  // Clear messages when chatRoom or receiverId changes
  useEffect(() => {
    setMessages([]);
  }, [chatRoom, receiverId]);

  useEffect(() => {
    const connect = async () => {
      try {
        // Disconnect from previous room if connected
        if (connectionRef.current) {
          await connectionRef.current.stop();
          connectionRef.current = null;
        }

        // Fetch messages for the new room/receiver
        await RefetchMessages(
          from === "group" ? senderId : { senderId, receiverId },
          {
            onSuccess: (data) => {
              console.log(data);
              setMessages(data);
            },
            onError: (err) => {
              console.error("Error fetching messages:", err);
              setError(err);
            },
          }
        );

        const conn = new HubConnectionBuilder()
          .withUrl("https://localhost:7201/chathub", { accessTokenFactory: getValidAccessToken })
          .withAutomaticReconnect()
          .configureLogging(LogLevel.Information)
          .build();

        conn.on("ReceiveMessage", (message) => {
          setMessages((prev) => addUniqueMessages(prev, [message]));
            if (from !== "group" && message.senderId === senderId) {
              markConversationRead(senderId)
                .then(() => setRefetchChats((p) => !p))
                .catch(() => {});
            } else {
              setRefetchChats((p) => !p);
            }
        });

        conn.on("UserJoinedRoom", (joinedSenderId) => {
          console.log(
            `User ${joinedSenderId} joined the chat room ${chatRoom}`
          );
        });

        await conn.start();
        connectionRef.current = conn;
        console.log("Connection established");
        await conn.invoke("JoinChatRoom", String(senderId), chatRoom);
        if (from !== "group") {
          markConversationRead(senderId)
            .then(() => setRefetchChats((p) => !p))
            .catch(() => {});
        }
        setConnecting(true);
      } catch (err) {
        setError(err);
        console.error("Connection failed:", err);
      }
    };

    connect();
    return () => {
      if (connectionRef.current) {
        connectionRef.current.off("ReceiveMessage");
        connectionRef.current.stop();
        setConnecting(false);
      }
    };
  }, [RefetchMessages, setRefetchChats, chatRoom, receiverId, senderId, from]);

  const sendMessage = async (message) => {
    console.log(receiverId, senderId);
    if (connectionRef.current && message.trim()) {
      try {
        const sentMessage = await connectionRef.current.invoke(
          "SendMessage",
          chatRoom,
          {
            content: message,
            readStatus: from === "group" ? "Read" : "UnRead",
            senderId: receiverId,
            receiverId: from === "group" ? null : senderId,
            groupId: from === "group" ? senderId : null,
            senderName: user?.username,
          }
        );

        setMessages((prevMessages) =>
          addUniqueMessages(prevMessages, [sentMessage])
        );
        setRefetchChats((p) => !p);
        if (from === "group") setGroupJoinedOrLeft((prev) => !prev);
      } catch (err) {
        console.error("Send message failed:", err);
        toast.error(
          err.message?.includes("cannot message this user")
            ? "You cannot message this user."
            : "Message could not be sent."
        );
      }
    }
  };

  return {
    messages,
    error: error || fetchError,
    sendMessage,
    loading: connecting || isLoading,
  };
}
